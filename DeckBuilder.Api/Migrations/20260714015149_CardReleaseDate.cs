using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckBuilder.Api.Migrations
{
    /// <inheritdoc />
    public partial class CardReleaseDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ReleaseDate",
                table: "Cards",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReleaseDate",
                table: "Cards");
        }
    }
}
