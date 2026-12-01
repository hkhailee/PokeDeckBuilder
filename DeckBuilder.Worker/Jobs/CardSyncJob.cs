using System.Text.Json;
using DeckBuilder.Api.Data;
using DeckBuilder.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace DeckBuilder.Worker.Jobs;

public class CardSyncJob(
    IHttpClientFactory httpFactory,
    IServiceScopeFactory scopeFactory,
    ILogger<CardSyncJob> logger) : BackgroundService
{
    private const int PageSize = 50;
    private const int EstimatedTotal = 18500;   // approx. full catalog size

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            await SyncAllCardsAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { /* shutdown */ }
        catch (Exception ex)
        {
            logger.LogError(ex, "Card sync failed");
        }
        // Runs once per container start for now; nightly timer comes later.
    }

    private async Task SyncAllCardsAsync(CancellationToken ct)
    {
        var http = httpFactory.CreateClient("pokemontcg");

        // Resume from where the data ends instead of re-pulling historic pages.
        int startCount;
        using (var scope0 = scopeFactory.CreateScope())
        {
            var db0 = scope0.ServiceProvider.GetRequiredService<AppDbContext>();
            startCount = await db0.Cards.CountAsync(ct);
        }
        var page = (startCount / PageSize) + 1;
        var total = startCount;
        var attempt = 0;

        if (startCount > 0)
            logger.LogInformation("Resuming sync at page {Page} ({Count:N0} cards already stored)", page, startCount);

        while (!ct.IsCancellationRequested)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync($"cards?page={page}&pageSize={PageSize}", ct);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                attempt++;
                if (attempt > 5)
                {
                    logger.LogError("Page {Page} timed out {Attempts} times; giving up for this run", page, attempt);
                    break;
                }
                logger.LogWarning("Timeout on page {Page} (attempt {Attempt}); retrying in {Delay}s",
                    page, attempt, 10 * attempt);
                await Task.Delay(TimeSpan.FromSeconds(10 * attempt), ct);
                continue;   // retry the same page
            }

            if (!response.IsSuccessStatusCode)
            {
                attempt++;
                var delay = (int)response.StatusCode == 429 ? 60 : 10 * attempt;
                if (attempt > 5)
                {
                    logger.LogError("Page {Page} failed {Attempts} times (last: HTTP {Status}); giving up for this run",
                        page, attempt, (int)response.StatusCode);
                    break;
                }
                logger.LogWarning("HTTP {Status} on page {Page} (attempt {Attempt}); retrying in {Delay}s",
                    (int)response.StatusCode, page, attempt, delay);
                await Task.Delay(TimeSpan.FromSeconds(delay), ct);
                continue;   // retry the same page
            }
            attempt = 0;   // reset only after a genuinely successful response

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var data = doc.RootElement.GetProperty("data");
            if (data.GetArrayLength() == 0) break;   // past the last page

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var ids = data.EnumerateArray()
                          .Select(c => c.GetProperty("id").GetString()!)
                          .ToList();
            var existing = await db.Cards
                .Where(c => ids.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, ct);

            var newOnPage = 0;
            foreach (var el in data.EnumerateArray())
            {
                var id = el.GetProperty("id").GetString()!;
                if (!existing.TryGetValue(id, out var card))
                {
                    card = new Card { Id = id };
                    db.Cards.Add(card);
                    newOnPage++;
                }
                MapCard(el, card);   // upsert: same mapping for new and existing
            }

            total += newOnPage;
            await db.SaveChangesAsync(ct);

            var pct = Math.Min(100.0, total * 100.0 / EstimatedTotal);
            var filled = (int)(pct / 5);                       // 20-char bar, 5% per block
            var bar = new string('█', filled) + new string('░', 20 - filled);
            logger.LogInformation("[{Bar}] {Pct,5:F1}%  page {Page} — {Total:N0} cards", bar, pct, page, total);

            page++;
            await Task.Delay(TimeSpan.FromMilliseconds(500), ct);   // politeness delay
        }

        logger.LogInformation("Card sync complete: {Total:N0} cards", total);
    }

    private static void MapCard(JsonElement el, Card card)
    {
        var set = el.GetProperty("set");
       
        card.Name = el.GetProperty("name").GetString()!;
        card.Supertype = el.GetProperty("supertype").GetString() ?? "";
        card.Subtypes = el.TryGetProperty("subtypes", out var st)
            ? string.Join(",", st.EnumerateArray().Select(x => x.GetString())) : null;
        card.SetId = set.GetProperty("id").GetString()!;
        card.SetName = set.TryGetProperty("name", out var sn) ? sn.GetString() : null;

        card.Number = el.GetProperty("number").GetString()!;
        card.Types = el.TryGetProperty("types", out var t)
            ? string.Join(",", t.EnumerateArray().Select(x => x.GetString())) : null;
        card.Hp = el.TryGetProperty("hp", out var hp) && int.TryParse(hp.GetString(), out var hpVal)
            ? hpVal : null;
        card.EvolvesFrom = el.TryGetProperty("evolvesFrom", out var ev) ? ev.GetString() : null;
        card.Rarity = el.TryGetProperty("rarity", out var r) ? r.GetString() : null;
        card.RegulationMark = el.TryGetProperty("regulationMark", out var rm) ? rm.GetString() : null;
        card.ReleaseDate = set.TryGetProperty("releaseDate", out var rd)
            && DateOnly.TryParseExact(rd.GetString(), "yyyy/MM/dd", out var rdVal)
            ? rdVal : null;

        if (el.TryGetProperty("images", out var img))
        {
            card.ImageUrlSmall = img.TryGetProperty("small", out var s) ? s.GetString() : null;
            card.ImageUrlLarge = img.TryGetProperty("large", out var l) ? l.GetString() : null;
        }

        card.LegalitiesJson = el.TryGetProperty("legalities", out var leg) ? leg.GetRawText() : "{}";
        card.RawJson = el.GetRawText();
        card.UpdatedAt = DateTimeOffset.UtcNow;
    }
}