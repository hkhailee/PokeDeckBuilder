namespace DeckBuilder.Shared.Models;

public class Card
{
    public string Id { get; set; } = null!;        // API's id, e.g. "sv3-125" — natural key
    public string Name { get; set; } = null!;
    public string Supertype { get; set; } = null!; // Pokémon / Trainer / Energy
    public string? Subtypes { get; set; }          // "Basic,ex" — flatten for now
    public string SetId { get; set; } = null!;
    public string? SetName { get; set; }
    public string Number { get; set; } = null!;
    public string? Types { get; set; }             // "Fire" etc.
    public int? Hp { get; set; }
    public string? EvolvesFrom { get; set; }
    public string? Rarity { get; set; }
    public string? ImageUrlSmall { get; set; }
    public string? ImageUrlLarge { get; set; }
    public string? RegulationMark { get; set; }    // F/G/H — drives Standard legality
    public string LegalitiesJson { get; set; } = "{}";
    public DateOnly? ReleaseDate { get; set; }
    public string RawJson { get; set; } = "{}";    // full API payload, jsonb
    public DateTimeOffset UpdatedAt { get; set; }
}