using DeckBuilder.Api.Data;
using DeckBuilder.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeckBuilder.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DecksController(MlClient ml, AppDbContext db) : ControllerBase
{
    public record EnrichedDeckCard(
        string CardId, int Count,
        string? Name, string? Supertype, string? ImageUrl, string? SetId);

    public record EnrichedDeckResponse(
        List<EnrichedDeckCard> Cards, string ModelVersion, int TotalCards);

    [HttpPost("generate")]
    public async Task<ActionResult<EnrichedDeckResponse>> Generate(
        DeckRequest request, CancellationToken ct)
    {
        if (request.SeedCardIds is not { Count: >= 1 and <= 5 })
            return BadRequest("Provide 1-5 seed card ids.");

        // Send seed names too, so older printings can be matched to their current version
        var seedIds = request.SeedCardIds;
        var seedNameById = await db.Cards
            .Where(c => seedIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var mlRequest = request with
        {
            SeedNames = seedIds.Select(id => seedNameById.GetValueOrDefault(id) ?? "").ToList()
        };

        DeckResponse? deck;
        try
        {
            deck = await ml.CompleteDeckAsync(mlRequest, ct);
        }
        catch (DeckRejectedException ex)
        {
            return UnprocessableEntity(new { message = ex.Message });
        }
        if (deck is null) return StatusCode(502, "ML service returned no deck.");

        // One query: fetch all referenced cards, index by id
        var ids = deck.Cards.Select(c => c.CardId).ToList();
        var cardInfo = await db.Cards
            .Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.Supertype, c.ImageUrlSmall, c.SetId })
            .ToDictionaryAsync(c => c.Id, ct);

        var enriched = deck.Cards.Select(c =>
            cardInfo.TryGetValue(c.CardId, out var info)
                ? new EnrichedDeckCard(c.CardId, c.Count, info.Name, info.Supertype, info.ImageUrlSmall, info.SetId)
                : new EnrichedDeckCard(c.CardId, c.Count, c.Name, null, c.ImageUrl, null))
            .ToList();

        return Ok(new EnrichedDeckResponse(
            enriched, deck.ModelVersion, enriched.Sum(c => c.Count)));
    }
}