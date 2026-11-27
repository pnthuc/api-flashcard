namespace AiFlashcard.Api.Models;

public class Flashcard
{
    public int Id { get; set; }
    public required string Question { get; set; }
    public required string Answer { get; set; }
    public string? Hint { get; set; }
    public string? Explanation { get; set; }
    public List<string> Tags { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int CollectionId { get; set; }
    public Collection? Collection { get; set; }

    // Spaced Repetition (SM-2 + FSRS)
    public int Interval { get; set; } = 0;
    public double EaseFactor { get; set; } = 2.5;
    public double Stability { get; set; } = 0;
    public double Difficulty { get; set; } = 5.0;
    public int Repetitions { get; set; } = 0;
    public int Lapses { get; set; } = 0;
    public DateTime NextReview { get; set; } = DateTime.UtcNow;
    public DateTime? LastReviewedAt { get; set; }

    public List<ReviewLog> ReviewLogs { get; set; } = [];
}
