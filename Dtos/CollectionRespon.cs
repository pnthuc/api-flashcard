namespace AiFlashcard.Api.Dtos;

public record CollectionResponse(
    int Id, 
    string Name, 
    string? Description
);