using DeckBuilder.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace DeckBuilder.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<TournamentDeck> TournamentDecks => Set<TournamentDeck>();
    public DbSet<TournamentDeckCard> TournamentDeckCards => Set<TournamentDeckCard>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Card>(e =>
        {
            e.Property(c => c.RawJson).HasColumnType("jsonb");
            e.Property(c => c.LegalitiesJson).HasColumnType("jsonb");
            e.HasIndex(c => c.Name);
            e.HasIndex(c => c.SetId);
        });
        /* gets tounament card data*/
        modelBuilder.Entity<TournamentDeck>(e =>
        {
            e.Property(d => d.RawDecklistJson).HasColumnType("jsonb");
            e.HasIndex(d => new { d.TournamentId, d.Player }).IsUnique();
        });
    }
}