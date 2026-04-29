namespace AiFlashcard.Api.Dtos;
public record CreateFlashcardRequest(string Question, string Answer, string? Hint);
public record UpdateFlashcardRequest(string Question, string Answer, string? Hint);