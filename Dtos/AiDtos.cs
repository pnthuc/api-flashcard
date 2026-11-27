namespace AiFlashcard.Api.Dtos;

public record AiGenerateCardsRequest(
    string? Topic = null,
    string? SourceText = null,
    int Count = 5,
    string Difficulty = "intermediate",
    string Language = "vi",
    List<string>? Tags = null,
    bool SaveToCollection = true
);

public record AiGeneratedCardItem(
    string Question,
    string Answer,
    string? Hint,
    string? Explanation,
    List<string>? Tags
);

public record AiGenerateCardsEnvelope(
    List<AiGeneratedCardItem> Cards
);

public record AiExplainCardRequest(
    string Language = "vi",
    bool SaveExplanation = true
);

public record AiExplainResponse(
    string Explanation,
    string Mnemonic,
    string Example,
    List<string> KeyTakeaways,
    bool Saved
);
