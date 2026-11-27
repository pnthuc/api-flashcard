using System.Security.Claims;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;

namespace AiFlashcard.Api.Endpoints;

public static class EndpointHelpers
{
    public static string GetUserId(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    public static CollectionResponse ToDto(this Collection c) => new(
        c.Id,
        c.Name,
        c.Description,
        c.Color,
        c.CreatedAt,
        c.UpdatedAt);

    public static FlashcardResponse ToDto(this Flashcard f, string? collectionName = null) => new(
        f.Id,
        f.Question,
        f.Answer,
        f.Hint,
        f.Explanation,
        f.Tags,
        f.CollectionId,
        collectionName ?? f.Collection?.Name,
        f.Interval,
        Math.Round(f.EaseFactor, 2),
        Math.Round(f.Stability, 2),
        Math.Round(f.Difficulty, 2),
        f.Repetitions,
        f.Lapses,
        f.NextReview,
        f.LastReviewedAt,
        f.CreatedAt);
}
