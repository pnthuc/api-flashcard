namespace AiFlashcard.Api.Dtos;

public record DashboardStats(
    int TotalCollections,
    int TotalCards,
    int DueToday,
    int MasteredCards
);