using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiFlashcard.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSRS : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "EaseFactor",
                table: "Flashcards",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "Interval",
                table: "Flashcards",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextReview",
                table: "Flashcards",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "Repetitions",
                table: "Flashcards",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EaseFactor",
                table: "Flashcards");

            migrationBuilder.DropColumn(
                name: "Interval",
                table: "Flashcards");

            migrationBuilder.DropColumn(
                name: "NextReview",
                table: "Flashcards");

            migrationBuilder.DropColumn(
                name: "Repetitions",
                table: "Flashcards");
        }
    }
}
