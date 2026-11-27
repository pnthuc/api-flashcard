using System.Text.Json;
using System.Text.Json.Nodes;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;
using Google.GenAI;
using Google.GenAI.Types;

namespace AiFlashcard.Api.Services;

public sealed class AiServiceException(string message, int statusCode = 502) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public interface IAiFlashcardService
{
    bool IsConfigured { get; }
    string ActiveModel { get; }
    Task<List<AiGeneratedCardItem>> GenerateCardsAsync(AiGenerateCardsRequest request, CancellationToken ct = default);
    Task<AiExplainResponse> ExplainCardAsync(Flashcard card, string language = "vi", CancellationToken ct = default);
}

public sealed class GeminiFlashcardService(IConfiguration config, ILogger<GeminiFlashcardService> logger) : IAiFlashcardService
{
    private const string DefaultModel = "gemini-4-hydrogen";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string CardsResponseSchemaJson = """
    {
      "type": "object",
      "properties": {
        "cards": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "question": { "type": "string", "description": "Concise, unambiguous active-recall question." },
              "answer": { "type": "string", "description": "Clear, accurate answer." },
              "hint": { "type": "string", "description": "Short cue without giving away the answer." },
              "explanation": { "type": "string", "description": "Brief deeper context or why the answer holds." },
              "tags": {
                "type": "array",
                "items": { "type": "string" },
                "description": "1 to 3 short lowercase topic tags."
              }
            },
            "required": ["question", "answer", "hint", "explanation", "tags"]
          }
        }
      },
      "required": ["cards"]
    }
    """;

    private const string ExplainResponseSchemaJson = """
    {
      "type": "object",
      "properties": {
        "explanation": { "type": "string", "description": "Clear, intuitive explanation of the concept." },
        "mnemonic": { "type": "string", "description": "Memorable hook, analogy, or acronym to remember the answer." },
        "example": { "type": "string", "description": "Concrete real-world or code example." },
        "keyTakeaways": {
          "type": "array",
          "items": { "type": "string" },
          "description": "2 to 4 concise bullet takeaways."
        }
      },
      "required": ["explanation", "mnemonic", "example", "keyTakeaways"]
    }
    """;

    private string? GetApiKey()
    {
        var configured = config["Gemini:ApiKey"];
        if (!string.IsNullOrWhiteSpace(configured) && !configured.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
        {
            return configured;
        }

        var envKey = System.Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        return string.IsNullOrWhiteSpace(envKey) ? null : envKey;
    }

    public bool IsConfigured => GetApiKey() is not null;

    public string ActiveModel
    {
        get
        {
            var configured = config["Gemini:Model"];
            if (string.IsNullOrWhiteSpace(configured)
                || configured.StartsWith("gemini-1.5", StringComparison.OrdinalIgnoreCase)
                || configured.StartsWith("gemini-2.0", StringComparison.OrdinalIgnoreCase)
                || configured.StartsWith("gemini-2.5", StringComparison.OrdinalIgnoreCase)
                || configured.Equals("gemini-flash-latest", StringComparison.OrdinalIgnoreCase))
            {
                return DefaultModel;
            }
            return configured;
        }
    }

    public async Task<List<AiGeneratedCardItem>> GenerateCardsAsync(AiGenerateCardsRequest request, CancellationToken ct = default)
    {
        var apiKey = GetApiKey() ?? throw new AiServiceException(
            "Chưa cấu hình Gemini API Key. Hãy đặt biến môi trường GEMINI_API_KEY hoặc cấu hình Gemini:ApiKey trong User Secrets / appsettings.",
            StatusCodes.Status503ServiceUnavailable);

        var count = Math.Clamp(request.Count, 1, 25);
        var language = string.IsNullOrWhiteSpace(request.Language) ? "vi" : request.Language.Trim();
        var difficulty = string.IsNullOrWhiteSpace(request.Difficulty) ? "intermediate" : request.Difficulty.Trim();

        var promptBuilder = new System.Text.StringBuilder();
        promptBuilder.AppendLine($"Generate exactly {count} high-quality spaced-repetition flashcards.");
        promptBuilder.AppendLine($"Output language: {language}.");
        promptBuilder.AppendLine($"Difficulty level: {difficulty}.");

        if (!string.IsNullOrWhiteSpace(request.Topic))
        {
            promptBuilder.AppendLine($"Target topic: {request.Topic.Trim()}");
        }

        if (request.Tags is { Count: > 0 })
        {
            promptBuilder.AppendLine($"Preferred tags to include where relevant: {string.Join(", ", request.Tags)}");
        }

        if (!string.IsNullOrWhiteSpace(request.SourceText))
        {
            promptBuilder.AppendLine("Extract and synthesize the most important testable concepts from the following source material:");
            promptBuilder.AppendLine("<source_material>");
            promptBuilder.AppendLine(request.SourceText.Trim());
            promptBuilder.AppendLine("</source_material>");
        }

        try
        {
            using var client = new Client(apiKey: apiKey);
            var genConfig = new GenerateContentConfig
            {
                SystemInstruction = new Content
                {
                    Parts =
                    [
                        new Part
                        {
                            Text = "You are an expert cognitive-science flashcard designer. Apply the minimum-information principle: each card tests one atomic idea with active recall, avoids yes/no trivia, and provides a subtle hint plus a crisp explanation."
                        }
                    ]
                },
                Temperature = 0.4,
                ResponseMimeType = "application/json",
                ResponseJsonSchema = JsonNode.Parse(CardsResponseSchemaJson)
            };

            var response = await client.Models.GenerateContentAsync(
                model: ActiveModel,
                contents: promptBuilder.ToString(),
                config: genConfig,
                cancellationToken: ct);

            var jsonText = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
            if (string.IsNullOrWhiteSpace(jsonText))
            {
                throw new AiServiceException("Gemini returned an empty response.");
            }

            var envelope = JsonSerializer.Deserialize<AiGenerateCardsEnvelope>(jsonText, JsonOpts);
            if (envelope?.Cards is null || envelope.Cards.Count == 0)
            {
                throw new AiServiceException("Gemini returned an empty card list.");
            }

            return envelope.Cards;
        }
        catch (AiServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Gemini GenerateCardsAsync failed using model {Model}", ActiveModel);
            throw new AiServiceException($"Không thể gọi Gemini API ({ex.Message}).", StatusCodes.Status502BadGateway);
        }
    }

    public async Task<AiExplainResponse> ExplainCardAsync(Flashcard card, string language = "vi", CancellationToken ct = default)
    {
        var apiKey = GetApiKey() ?? throw new AiServiceException(
            "Chưa cấu hình Gemini API Key. Hãy đặt biến môi trường GEMINI_API_KEY hoặc cấu hình Gemini:ApiKey trong User Secrets / appsettings.",
            StatusCodes.Status503ServiceUnavailable);

        var lang = string.IsNullOrWhiteSpace(language) ? "vi" : language.Trim();
        var prompt = $"""
        Explain the following flashcard deeply so a learner truly understands and remembers it.
        Output language: {lang}.

        Question: {card.Question}
        Answer: {card.Answer}
        {(string.IsNullOrWhiteSpace(card.Hint) ? "" : $"Existing Hint: {card.Hint}")}
        """;

        try
        {
            using var client = new Client(apiKey: apiKey);
            var genConfig = new GenerateContentConfig
            {
                SystemInstruction = new Content
                {
                    Parts =
                    [
                        new Part
                        {
                            Text = "You are a patient tutor who explains concepts intuitively with analogies, mnemonics, and concrete examples."
                        }
                    ]
                },
                Temperature = 0.3,
                ResponseMimeType = "application/json",
                ResponseJsonSchema = JsonNode.Parse(ExplainResponseSchemaJson)
            };

            var response = await client.Models.GenerateContentAsync(
                model: ActiveModel,
                contents: prompt,
                config: genConfig,
                cancellationToken: ct);

            var jsonText = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
            if (string.IsNullOrWhiteSpace(jsonText))
            {
                throw new AiServiceException("Gemini returned an empty explanation.");
            }

            var parsed = JsonSerializer.Deserialize<AiExplainResponse>(jsonText, JsonOpts)
                ?? throw new AiServiceException("Invalid explanation JSON from Gemini.");

            return parsed;
        }
        catch (AiServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Gemini ExplainCardAsync failed for card {CardId}", card.Id);
            throw new AiServiceException($"Không thể gọi Gemini API ({ex.Message}).", StatusCodes.Status502BadGateway);
        }
    }
}
