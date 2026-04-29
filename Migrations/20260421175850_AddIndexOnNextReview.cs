using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiFlashcard.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddIndexOnNextReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Flashcards_NextReview",
                table: "Flashcards",
                column: "NextReview");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Flashcards_NextReview",
                table: "Flashcards");
        }
    }
}
