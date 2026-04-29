namespace AiFlashcard.Api.Models;

public class Collection
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string UserId { get; set; } = string.Empty;
    public List<Flashcard> Flashcards { get; set; } = [];
}