namespace DeckBuilder.Shared.Models;

public class TournamentDeck
{
    public int Id { get; set; }
    public string TournamentId { get; set; } = null!;
    public string TournamentName { get; set; } = null!;
    public DateTimeOffset TournamentDate { get; set; }
    public int TournamentPlayers { get; set; }
    public string Format { get; set; } = null!;
    public string Player { get; set; } = null!;
    public int Placing { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public string RawDecklistJson { get; set; } = "{}";

    public List<TournamentDeckCard> Cards { get; set; } = [];
}