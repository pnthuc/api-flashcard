namespace AiFlashcard.Api.Dtos;

public record ReviewRequest(
    int? Quality = null,
    int? Rating = null,
    string Algorithm = "FSRS",
    int? DurationMs = null
)
{
    public int EffectiveScore => Rating ?? Quality ?? 0;
}

public record IntervalPreviewDto(
    int AgainDays,
    string AgainLabel,
    int HardDays,
    string HardLabel,
    int GoodDays,
    string GoodLabel,
    int EasyDays,
    string EasyLabel
);

public record StudyCardResponse(
    int Id,
    string Question,
    string Answer,
    string? Hint,
    string? Explanation,
    List<string> Tags,
    int CollectionId,
    string CollectionName,
    string CollectionColor,
    int Interval,
    int Repetitions,
    int Lapses,
    DateTime NextReview,
    IntervalPreviewDto FsrsPreview,
    IntervalPreviewDto Sm2Preview
);

public record ReviewResponse(
    string Message,
    int CardId,
    string Algorithm,
    int Interval,
    double EaseFactor,
    double Stability,
    double Difficulty,
    int Repetitions,
    int Lapses,
    DateTime NextReview
);

public record DailyReviewActivityDto(
    string Date,
    int Count
);

public record DashboardStatsResponse(
    int TotalCollections,
    int TotalCards,
    int DueToday,
    int MasteredCards,
    int LearningCards,
    int NewCards,
    int ReviewedToday,
    int CurrentStreak,
    int LongestStreak,
    List<DailyReviewActivityDto> DailyActivity
);
