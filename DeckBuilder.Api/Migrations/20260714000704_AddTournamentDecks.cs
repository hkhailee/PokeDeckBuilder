using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DeckBuilder.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentDecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TournamentDecks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TournamentId = table.Column<string>(type: "text", nullable: false),
                    TournamentName = table.Column<string>(type: "text", nullable: false),
                    TournamentDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TournamentPlayers = table.Column<int>(type: "integer", nullable: false),
                    Format = table.Column<string>(type: "text", nullable: false),
                    Player = table.Column<string>(type: "text", nullable: false),
                    Placing = table.Column<int>(type: "integer", nullable: false),
                    Wins = table.Column<int>(type: "integer", nullable: false),
                    Losses = table.Column<int>(type: "integer", nullable: false),
                    RawDecklistJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentDecks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TournamentDeckCards",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TournamentDeckId = table.Column<int>(type: "integer", nullable: false),
                    CardId = table.Column<string>(type: "text", nullable: true),
                    CardName = table.Column<string>(type: "text", nullable: false),
                    Count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentDeckCards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentDeckCards_TournamentDecks_TournamentDeckId",
                        column: x => x.TournamentDeckId,
                        principalTable: "TournamentDecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TournamentDeckCards_TournamentDeckId",
                table: "TournamentDeckCards",
                column: "TournamentDeckId");

            migrationBuilder.CreateIndex(
                name: "IX_TournamentDecks_TournamentId_Player",
                table: "TournamentDecks",
                columns: new[] { "TournamentId", "Player" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TournamentDeckCards");

            migrationBuilder.DropTable(
                name: "TournamentDecks");
        }
    }
}
