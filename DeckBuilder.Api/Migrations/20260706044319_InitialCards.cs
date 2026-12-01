using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckBuilder.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cards",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Supertype = table.Column<string>(type: "text", nullable: false),
                    Subtypes = table.Column<string>(type: "text", nullable: true),
                    SetId = table.Column<string>(type: "text", nullable: false),
                    Number = table.Column<string>(type: "text", nullable: false),
                    Types = table.Column<string>(type: "text", nullable: true),
                    Hp = table.Column<int>(type: "integer", nullable: true),
                    EvolvesFrom = table.Column<string>(type: "text", nullable: true),
                    Rarity = table.Column<string>(type: "text", nullable: true),
                    ImageUrlSmall = table.Column<string>(type: "text", nullable: true),
                    ImageUrlLarge = table.Column<string>(type: "text", nullable: true),
                    RegulationMark = table.Column<string>(type: "text", nullable: true),
                    LegalitiesJson = table.Column<string>(type: "jsonb", nullable: false),
                    RawJson = table.Column<string>(type: "jsonb", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cards", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cards_Name",
                table: "Cards",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Cards_SetId",
                table: "Cards",
                column: "SetId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cards");
        }
    }
}
