namespace AiFlashcard.Api.Dtos;

public record FlashcardResponse(
    int Id, 
    string Question, 
    string Answer, 
    string? Hint, 
    int CollectionId
);