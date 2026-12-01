using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckBuilder.Api.Migrations
{
    /// <inheritdoc />
    public partial class CardSetName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SetName",
                table: "Cards",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SetName",
                table: "Cards");
        }
    }
}
