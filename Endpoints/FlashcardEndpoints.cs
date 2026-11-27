using System.Security.Claims;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;
using AiFlashcard.Api.Services;
using AiFlashcard.Api.Validators;
using Microsoft.EntityFrameworkCore;

namespace AiFlashcard.Api.Endpoints;

public static class FlashcardEndpoints
{
    public static void MapFlashcardEndpoints(this WebApplication app)
    {
        var collectionCards = app.MapGroup("/collections/{collectionId:int}/flashcards")
            .WithTags("Flashcards")
            .RequireAuthorization();

        collectionCards.MapGet("/", async (
            int collectionId,
            string? search,
            string? tag,
            string? status,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var collection = await db.Collections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == collectionId && c.UserId == userId, ct);

            if (collection is null) return Results.NotFound();

            var query = db.Flashcards
                .AsNoTracking()
                .Where(f => f.CollectionId == collectionId);

            var now = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = status.Trim().ToLowerInvariant() switch
                {
                    "due" => query.Where(f => f.NextReview <= now),
                    "new" => query.Where(f => f.Repetitions == 0 && f.Lapses == 0),
                    "learning" => query.Where(f => f.Repetitions > 0 && f.Interval <= 21),
                    "mastered" => query.Where(f => f.Interval > 21),
                    _ => query
                };
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(f =>
                    f.Question.ToLower().Contains(term) ||
                    f.Answer.ToLower().Contains(term) ||
                    (f.Hint != null && f.Hint.ToLower().Contains(term)));
            }

            var list = await query
                .OrderByDescending(f => f.CreatedAt)
                .ToListAsync(ct);

            if (!string.IsNullOrWhiteSpace(tag))
            {
                var normalizedTag = tag.Trim().ToLowerInvariant();
                list = list.Where(f => f.Tags.Any(t => t.Equals(normalizedTag, StringComparison.OrdinalIgnoreCase))).ToList();
            }

            return Results.Ok(list.Select(c => c.ToDto(collection.Name)));
        })
        .WithSummary("List flashcards in a collection with optional search, tag, and SRS status filters.");

        collectionCards.MapPost("/", async (
            int collectionId,
            CreateFlashcardRequest req,
            AppDbContext db,
            ICardImportExportService tagHelper,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == collectionId && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            var now = DateTime.UtcNow;
            var newCard = new Flashcard
            {
                Question = req.Question.Trim(),
                Answer = req.Answer.Trim(),
                Hint = string.IsNullOrWhiteSpace(req.Hint) ? null : req.Hint.Trim(),
                Explanation = string.IsNullOrWhiteSpace(req.Explanation) ? null : req.Explanation.Trim(),
                Tags = tagHelper.NormalizeTags(req.Tags),
                CollectionId = collectionId,
                CreatedAt = now,
                UpdatedAt = now,
                NextReview = now
            };

            db.Flashcards.Add(newCard);
            collection.UpdatedAt = now;
            await db.SaveChangesAsync(ct);

            return Results.Created($"/collections/{collectionId}/flashcards/{newCard.Id}", newCard.ToDto(collection.Name));
        })
        .WithValidation<CreateFlashcardRequest>()
        .WithSummary("Create a new flashcard inside a collection.");

        collectionCards.MapPut("/{id:int}", async (
            int collectionId,
            int id,
            UpdateFlashcardRequest req,
            AppDbContext db,
            ICardImportExportService tagHelper,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var card = await db.Flashcards
                .Include(f => f.Collection)
                .FirstOrDefaultAsync(f =>
                    f.Id == id &&
                    f.CollectionId == collectionId &&
                    f.Collection!.UserId == user.GetUserId(), ct);

            if (card is null) return Results.NotFound();

            var now = DateTime.UtcNow;
            card.Question = req.Question.Trim();
            card.Answer = req.Answer.Trim();
            card.Hint = string.IsNullOrWhiteSpace(req.Hint) ? null : req.Hint.Trim();
            card.Explanation = string.IsNullOrWhiteSpace(req.Explanation) ? null : req.Explanation.Trim();
            if (req.Tags is not null)
            {
                card.Tags = tagHelper.NormalizeTags(req.Tags);
            }
            card.UpdatedAt = now;
            card.Collection!.UpdatedAt = now;

            await db.SaveChangesAsync(ct);
            return Results.Ok(card.ToDto(card.Collection.Name));
        })
        .WithValidation<UpdateFlashcardRequest>()
        .WithSummary("Update an existing flashcard.");

        collectionCards.MapDelete("/{id:int}", async (
            int collectionId,
            int id,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var card = await db.Flashcards
                .Include(f => f.Collection)
                .FirstOrDefaultAsync(f =>
                    f.Id == id &&
                    f.CollectionId == collectionId &&
                    f.Collection!.UserId == user.GetUserId(), ct);

            if (card is null) return Results.NotFound();

            card.Collection!.UpdatedAt = DateTime.UtcNow;
            db.Flashcards.Remove(card);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { message = "Deleted flashcard." });
        })
        .WithSummary("Delete a flashcard from a collection.");

        var flashcards = app.MapGroup("/flashcards")
            .WithTags("Flashcards")
            .RequireAuthorization();

        flashcards.MapGet("/", async (
            string? search,
            string? tag,
            int? collectionId,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var query = db.Flashcards
                .AsNoTracking()
                .Include(f => f.Collection)
                .Where(f => f.Collection!.UserId == userId);

            if (collectionId.HasValue)
            {
                query = query.Where(f => f.CollectionId == collectionId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLowerInvariant();
                query = query.Where(f =>
                    f.Question.ToLower().Contains(term) ||
                    f.Answer.ToLower().Contains(term) ||
                    (f.Hint != null && f.Hint.ToLower().Contains(term)));
            }

            var list = await query
                .OrderByDescending(f => f.UpdatedAt)
                .Take(200)
                .ToListAsync(ct);

            if (!string.IsNullOrWhiteSpace(tag))
            {
                var normalizedTag = tag.Trim().ToLowerInvariant();
                list = list.Where(f => f.Tags.Any(t => t.Equals(normalizedTag, StringComparison.OrdinalIgnoreCase))).ToList();
            }

            return Results.Ok(list.Select(f => f.ToDto()));
        })
        .WithSummary("Global search & tag filter across all user flashcards.");

        flashcards.MapGet("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var card = await db.Flashcards
                .AsNoTracking()
                .Include(f => f.Collection)
                .FirstOrDefaultAsync(f => f.Id == id && f.Collection!.UserId == user.GetUserId(), ct);

            return card is null ? Results.NotFound() : Results.Ok(card.ToDto());
        })
        .WithSummary("Get a single flashcard by ID.");

        app.MapGet("/tags", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var cards = await db.Flashcards
                .AsNoTracking()
                .Where(f => f.Collection!.UserId == userId)
                .Select(f => f.Tags)
                .ToListAsync(ct);

            var tags = cards
                .SelectMany(t => t)
                .GroupBy(t => t)
                .Select(g => new TagCountDto(g.Key, g.Count()))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Tag)
                .ToList();

            return Results.Ok(tags);
        })
        .WithTags("Flashcards")
        .RequireAuthorization()
        .WithSummary("List all distinct tags and counts across user flashcards.");
    }
}
