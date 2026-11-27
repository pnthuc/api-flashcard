namespace AiFlashcard.Api.Dtos;

public record CreateFlashcardRequest(
    string Question,
    string Answer,
    string? Hint = null,
    string? Explanation = null,
    List<string>? Tags = null
);

public record UpdateFlashcardRequest(
    string Question,
    string Answer,
    string? Hint = null,
    string? Explanation = null,
    List<string>? Tags = null
);

public record FlashcardResponse(
    int Id,
    string Question,
    string Answer,
    string? Hint,
    string? Explanation,
    List<string> Tags,
    int CollectionId,
    string? CollectionName,
    int Interval,
    double EaseFactor,
    double Stability,
    double Difficulty,
    int Repetitions,
    int Lapses,
    DateTime NextReview,
    DateTime? LastReviewedAt,
    DateTime CreatedAt
);

public record ImportCardsRequest(
    string Content,
    string Format = "auto",
    List<string>? DefaultTags = null
);

public record ImportResultResponse(
    int ImportedCount,
    int SkippedCount,
    List<string> Warnings,
    List<FlashcardResponse> Cards
);
