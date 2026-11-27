namespace AiFlashcard.Api.Dtos;

public record CreateCollectionRequest(
    string Name,
    string? Description = null,
    string? Color = "#6366f1"
);

public record UpdateCollectionRequest(
    string Name,
    string? Description = null,
    string? Color = "#6366f1"
);

public record CollectionResponse(
    int Id,
    string Name,
    string? Description,
    string Color,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record CollectionSummaryResponse(
    int Id,
    string Name,
    string? Description,
    string Color,
    int TotalCount,
    int DueTodayCount,
    int MasteredCount,
    int LearningCount,
    int NewCount,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public record CollectionDashboardResponse(
    int Id,
    string CollectionName,
    string? Description,
    string Color,
    int TotalCards,
    int NewCards,
    int DueToday,
    int MasteredCards,
    int LearningCards,
    List<TagCountDto> TopTags
);

public record TagCountDto(string Tag, int Count);
