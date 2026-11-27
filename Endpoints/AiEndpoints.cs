using System.Security.Claims;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;
using AiFlashcard.Api.Services;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace AiFlashcard.Api.Endpoints;

public static class AiEndpoints
{
    public static void MapAiEndpoints(this WebApplication app)
    {
        app.MapGet("/ai/status", (IAiFlashcardService aiService) =>
            Results.Ok(new
            {
                configured = aiService.IsConfigured,
                model = aiService.ActiveModel
            }))
            .WithTags("Gemini AI")
            .RequireAuthorization()
            .WithSummary("Check whether Gemini AI is configured and view the active model.");

        app.MapPost("/collections/{collectionId:int}/generate", async (
            int collectionId,
            string? topic,
            HttpRequest httpRequest,
            AppDbContext db,
            IAiFlashcardService aiService,
            ICardImportExportService tagHelper,
            IValidator<AiGenerateCardsRequest> validator,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == collectionId && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            AiGenerateCardsRequest? req = null;
            if (httpRequest.ContentLength is > 0
                || (httpRequest.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) ?? false))
            {
                try
                {
                    req = await httpRequest.ReadFromJsonAsync<AiGenerateCardsRequest>(cancellationToken: ct);
                }
                catch
                {
                    // Fall back to query param if body wasn't valid JSON
                }
            }

            req ??= new AiGenerateCardsRequest(Topic: topic);
            if (string.IsNullOrWhiteSpace(req.Topic) && !string.IsNullOrWhiteSpace(topic))
            {
                req = req with { Topic = topic };
            }

            var validation = await validator.ValidateAsync(req, ct);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.ToDictionary());
            }

            try
            {
                var generated = await aiService.GenerateCardsAsync(req, ct);
                var now = DateTime.UtcNow;
                var baseTags = tagHelper.NormalizeTags(req.Tags);

                var entities = generated.Select(item =>
                {
                    var mergedTags = tagHelper.NormalizeTags(baseTags.Concat(item.Tags ?? []));
                    return new Flashcard
                    {
                        Question = item.Question.Trim(),
                        Answer = item.Answer.Trim(),
                        Hint = string.IsNullOrWhiteSpace(item.Hint) ? null : item.Hint.Trim(),
                        Explanation = string.IsNullOrWhiteSpace(item.Explanation) ? null : item.Explanation.Trim(),
                        Tags = mergedTags,
                        CollectionId = collectionId,
                        CreatedAt = now,
                        UpdatedAt = now,
                        NextReview = now
                    };
                }).ToList();

                if (req.SaveToCollection)
                {
                    db.Flashcards.AddRange(entities);
                    collection.UpdatedAt = now;
                    await db.SaveChangesAsync(ct);
                }

                return Results.Ok(entities.Select(c => c.ToDto(collection.Name)));
            }
            catch (AiServiceException ex)
            {
                return Results.Problem(
                    title: "AI Generation Error",
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        })
        .WithTags("Gemini AI")
        .RequireAuthorization()
        .RequireRateLimiting("ai")
        .WithSummary("Generate flashcards from a topic or long document using Gemini Structured Outputs.");

        app.MapPost("/flashcards/{id:int}/explain", async (
            int id,
            AiExplainCardRequest? req,
            AppDbContext db,
            IAiFlashcardService aiService,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var card = await db.Flashcards
                .Include(f => f.Collection)
                .FirstOrDefaultAsync(f => f.Id == id && f.Collection!.UserId == user.GetUserId(), ct);

            if (card is null) return Results.NotFound();

            var effectiveReq = req ?? new AiExplainCardRequest();

            try
            {
                var result = await aiService.ExplainCardAsync(card, effectiveReq.Language, ct);
                bool saved = false;

                if (effectiveReq.SaveExplanation)
                {
                    var formatted = $"{result.Explanation}\n\n💡 Mẹo nhớ: {result.Mnemonic}\n📌 Ví dụ: {result.Example}";
                    card.Explanation = formatted;
                    if (string.IsNullOrWhiteSpace(card.Hint) && !string.IsNullOrWhiteSpace(result.Mnemonic))
                    {
                        card.Hint = result.Mnemonic;
                    }
                    card.UpdatedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync(ct);
                    saved = true;
                }

                return Results.Ok(result with { Saved = saved });
            }
            catch (AiServiceException ex)
            {
                return Results.Problem(
                    title: "AI Explanation Error",
                    detail: ex.Message,
                    statusCode: ex.StatusCode);
            }
        })
        .WithTags("Gemini AI")
        .RequireAuthorization()
        .RequireRateLimiting("ai")
        .WithSummary("Generate deep explanation, mnemonic, and example for a flashcard using Gemini.");
    }
}
