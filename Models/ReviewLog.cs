namespace AiFlashcard.Api.Models;

public class ReviewLog
{
    public int Id { get; set; }
    public int FlashcardId { get; set; }
    public Flashcard? Flashcard { get; set; }
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// Rating 1..4 (1 = Again, 2 = Hard, 3 = Good, 4 = Easy) or SM-2 1..5
    /// </summary>
    public int Rating { get; set; }
    public string Algorithm { get; set; } = "FSRS";
    public int IntervalBefore { get; set; }
    public int IntervalAfter { get; set; }
    public double EaseFactorAfter { get; set; }
    public double StabilityAfter { get; set; }
    public int? DurationMs { get; set; }
    public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;
}
