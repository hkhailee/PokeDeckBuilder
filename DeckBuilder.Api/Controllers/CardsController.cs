// class is able to call the Postgres, do SQL and return results back to the web .tsx that calls it
//  full journey of typing "char": browser → (HTTP) → API → (SQL over Docker network) → Postgres → back → back
using DeckBuilder.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeckBuilder.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CardsController(AppDbContext db) : ControllerBase
{
    private static readonly string[] LegalMarks = ["G", "H", "I", "J"];

    [HttpGet("search")]

    public async Task<ActionResult> Search(
        [FromQuery] string q, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return Ok(Array.Empty<object>());

        var results = await db.Cards
            .Where(c => EF.Functions.ILike(c.Name, $"%{q}%"))
            .OrderByDescending(c => c.RegulationMark != null && LegalMarks.Contains(c.RegulationMark)) // Standard-legal first
            .ThenByDescending(c => EF.Functions.ILike(c.Name, $"{q}%"))   // names that start with the query
            .ThenByDescending(c => c.ReleaseDate.HasValue)   // dated cards first
            .ThenByDescending(c => c.ReleaseDate)
            .ThenBy(c => c.Name)
            .Take(Math.Clamp(limit, 1, 200))
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.SetId,
                c.Rarity,
                c.Supertype,
                c.SetName,
                ImageUrl = c.ImageUrlSmall,
                InRotation = c.RegulationMark != null && LegalMarks.Contains(c.RegulationMark)
            })
            .ToListAsync(ct);

        return Ok(results);
    }
}