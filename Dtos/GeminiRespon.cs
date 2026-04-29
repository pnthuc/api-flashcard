namespace AiFlashcard.Api.Dtos;
public record GeminiResponse { public List<Candidate> Candidates { get; set; } = []; }
public record Candidate { public Content Content { get; set; } = new(); }
public record Content { public List<Part> Parts { get; set; } = []; }
public record Part { public string Text { get; set; } = ""; }