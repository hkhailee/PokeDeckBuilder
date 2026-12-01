namespace DeckBuilder.Shared.Models;

public class TournamentDeckCard
{
    public int Id { get; set; }
    public int TournamentDeckId { get; set; }
    public TournamentDeck TournamentDeck { get; set; } = null!;
    public string? CardId { get; set; }
    public string CardName { get; set; } = null!;
    public int Count { get; set; }
}