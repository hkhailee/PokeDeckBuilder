using System.Text.Json;
using DeckBuilder.Api.Data;
using DeckBuilder.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace DeckBuilder.Worker.Jobs;

public class DecklistSyncJob(
    IHttpClientFactory httpFactory,
    IServiceScopeFactory scopeFactory,
    ILogger<DecklistSyncJob> logger) : BackgroundService
{
    private const int TournamentPages = 3;     // 3 pages x 100 = last ~300 tournaments; widen later

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await WaitForSchemaAsync(ct);

        var firstRun = true;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!firstRun || !await HasRecentDataAsync(ct))
                    await SyncDecklistsAsync(ct);
                else
                    logger.LogInformation("Decklist data is fresh; skipping startup sync.");
                firstRun = false;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Decklist sync failed");
            }

            var now = DateTimeOffset.Now;
            var nextRun = now.Date.AddDays(1).AddHours(4);   // 4 AM, an hour after card sync
            logger.LogInformation("Next decklist sync at {NextRun}", nextRun);
            await Task.Delay(nextRun - now, ct);
        }
    }

    private async Task WaitForSchemaAsync(CancellationToken ct)
    {
        // The API applies migrations; this container might boot first.
        for (var i = 0; i < 12 && !ct.IsCancellationRequested; i++)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.TournamentDecks.AnyAsync(ct);   // probe: throws if table missing
                return;
            }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P01")
            {
                logger.LogInformation("Waiting for migrations to apply ({Attempt}/12)...", i + 1);
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
            }
        }
    }

    private async Task<bool> HasRecentDataAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var newest = await db.TournamentDecks
            .MaxAsync(d => (DateTimeOffset?)d.TournamentDate, ct);
        return newest > DateTimeOffset.UtcNow.AddDays(-3);
    }

    private async Task SyncDecklistsAsync(CancellationToken ct)
    {
        var http = httpFactory.CreateClient("limitless");
        var totalDecks = 0;

        // Load lookup structures once; all membership checks happen in memory.
        HashSet<string> knownCardIds;
        Dictionary<string, string> setCodeMap;   // official code (e.g. "SSP") -> our set id (e.g. "sv8")
        using (var idScope = scopeFactory.CreateScope())
        {
            var idDb = idScope.ServiceProvider.GetRequiredService<AppDbContext>();

            knownCardIds = (await idDb.Cards.Select(c => c.Id).ToListAsync(ct)).ToHashSet();

            var setPairs = await idDb.Database
                   .SqlQuery<SetCodePair>($$"""
                        SELECT DISTINCT
                            "RawJson"::jsonb #>> '{set,ptcgoCode}' AS "Code",
                            "SetId"
                        FROM "Cards"
                        WHERE "RawJson"::jsonb #>> '{set,ptcgoCode}' IS NOT NULL
                        """)
                   .ToListAsync(ct);

            setCodeMap = setPairs
                .GroupBy(x => x.Code.ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First().SetId);
            // Manual overrides for codes the catalog metadata lacks or gets wrong
            var overrides = new Dictionary<string, string>
            {
                ["SVI"] = "sv1",
            };
            foreach (var (code, setId) in overrides)
                setCodeMap[code] = setId;
        }
        logger.LogInformation("Loaded {Cards:N0} card IDs and {Sets} set-code mappings",
            knownCardIds.Count, setCodeMap.Count);

        for (var page = 1; page <= TournamentPages && !ct.IsCancellationRequested; page++)
        {
            using var tournaments = await GetJsonAsync(http,
                $"tournaments?game=PTCG&format=STANDARD&limit=100&page={page}", ct);
            if (tournaments is null) break;

            foreach (var t in tournaments.RootElement.EnumerateArray())
            {
                if (ct.IsCancellationRequested) break;
                var tournamentId = t.GetProperty("id").GetString()!;

                // Skip tournaments we've already ingested
                using (var checkScope = scopeFactory.CreateScope())
                {
                    var checkDb = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
                    if (await checkDb.TournamentDecks.AnyAsync(d => d.TournamentId == tournamentId, ct))
                        continue;
                }

                using var details = await GetJsonAsync(http, $"tournaments/{tournamentId}/details", ct);
                if (details is null) continue;
                if (!details.RootElement.TryGetProperty("decklists", out var dl) || !dl.GetBoolean())
                    continue;

                using var standings = await GetJsonAsync(http, $"tournaments/{tournamentId}/standings", ct);
                if (standings is null) continue;

                try
                {
                    var added = await StoreTournamentAsync(t, standings, knownCardIds, setCodeMap, ct);
                    totalDecks += added;
                    if (added > 0)
                        logger.LogInformation("Stored {Count} decklists from '{Name}' ({Total} total)",
                            added, t.GetProperty("name").GetString(), totalDecks);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Skipping tournament {Id} due to error", tournamentId);
                }

                await Task.Delay(1500, ct);   // keyless politeness between tournaments
            }
        }

        logger.LogInformation("Decklist sync complete: {Total} new decks", totalDecks);
    }

    private record SetCodePair(string Code, string SetId);

    private async Task<int> StoreTournamentAsync(
        JsonElement t, JsonDocument standings,
        HashSet<string> knownCardIds, Dictionary<string, string> setCodeMap,
        CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var added = 0;
        foreach (var p in standings.RootElement.EnumerateArray())
        {
            if (!p.TryGetProperty("decklist", out var deckEl) || deckEl.ValueKind != JsonValueKind.Object)
                continue;

            var record = p.TryGetProperty("record", out var r) ? r : default;
            var deck = new TournamentDeck
            {
                TournamentId = t.GetProperty("id").GetString()!,
                TournamentName = t.GetProperty("name").GetString() ?? "",
                TournamentDate = t.GetProperty("date").GetDateTimeOffset(),
                TournamentPlayers = GetIntOrDefault(t, "players"),
                Format = t.GetProperty("format").GetString() ?? "STANDARD",
                Player = p.GetProperty("player").GetString() ?? "unknown",
                Placing = GetIntOrDefault(p, "placing", 9999),   // dropped/unplaced sink to the bottom
                Wins = record.ValueKind == JsonValueKind.Object ? GetIntOrDefault(record, "wins") : 0,
                Losses = record.ValueKind == JsonValueKind.Object ? GetIntOrDefault(record, "losses") : 0,
                RawDecklistJson = deckEl.GetRawText()
            };

            foreach (var section in deckEl.EnumerateObject())          // pokemon / trainer / energy
            {
                if (section.Value.ValueKind != JsonValueKind.Array) continue;
                foreach (var cardEl in section.Value.EnumerateArray())
                {
                    var count = GetIntOrDefault(cardEl, "count", 1);
                    var set = cardEl.TryGetProperty("set", out var s) ? s.GetString() : null;
                    var num = cardEl.TryGetProperty("number", out var n) ? n.GetString() : null;
                    var name = cardEl.TryGetProperty("name", out var nm) ? nm.GetString() ?? "?" : "?";

                    string? mappedId = null;
                    if (set is not null && num is not null)
                    {
                        // Translate official set code (SSP) to catalog set id (sv8), then probe.
                        var setId = setCodeMap.TryGetValue(set.ToUpperInvariant(), out var mapped)
                            ? mapped : set.ToLowerInvariant();
                        var candidate = $"{setId}-{num}";
                        if (knownCardIds.Contains(candidate))
                            mappedId = candidate;
                        else if (knownCardIds.Contains($"{set.ToLowerInvariant()}-{num}"))
                            mappedId = $"{set.ToLowerInvariant()}-{num}";   // fallback: direct match
                    }

                    deck.Cards.Add(new TournamentDeckCard
                    {
                        CardId = mappedId,
                        CardName = name,
                        Count = count
                    });
                }
            }

            db.TournamentDecks.Add(deck);
            added++;
        }

        await db.SaveChangesAsync(ct);
        return added;
    }

    private static int GetIntOrDefault(JsonElement el, string prop, int fallback = 0) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetInt32() : fallback;

    private async Task<JsonDocument?> GetJsonAsync(HttpClient http, string path, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            try
            {
                var response = await http.GetAsync(path, ct);
                if ((int)response.StatusCode == 429)
                {
                    logger.LogWarning("Rate limited on {Path}; waiting 60s", path);
                    await Task.Delay(TimeSpan.FromSeconds(60), ct);
                    continue;
                }
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("HTTP {Status} on {Path} (attempt {Attempt})",
                        (int)response.StatusCode, path, attempt);
                    await Task.Delay(TimeSpan.FromSeconds(10 * attempt), ct);
                    continue;
                }
                return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Timeout on {Path} (attempt {Attempt})", path, attempt);
                await Task.Delay(TimeSpan.FromSeconds(10 * attempt), ct);
            }
        }
        return null;   // give up on this path; caller skips
    }
}