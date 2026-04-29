namespace AiFlashcard.Api.Models;

public class Flashcard
{
    public int Id { get; set; }
    public required string Question { get; set; }
    public required string Answer { get; set; }
    public string? Hint { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int CollectionId { get; set; }
    public Collection? Collection { get; set; }
    public int Interval { get; set; } = 0;      
    public double EaseFactor { get; set; } = 2.5; 
    public int Repetitions { get; set; } = 0;   
    public DateTime NextReview { get; set; } = DateTime.UtcNow; 
}