using System.Security.Claims;
using System.Text;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;
using AiFlashcard.Api.Services;
using AiFlashcard.Api.Validators;
using Microsoft.EntityFrameworkCore;

namespace AiFlashcard.Api.Endpoints;

public static class CollectionEndpoints
{
    public static void MapCollectionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/collections")
            .WithTags("Collections")
            .RequireAuthorization();

        group.MapGet("/", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var list = await db.Collections
                .AsNoTracking()
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.UpdatedAt)
                .Select(c => c.ToDto())
                .ToListAsync(ct);

            return Results.Ok(list);
        })
        .WithSummary("List all collections owned by the current user.");

        group.MapGet("/with-count", async (AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var now = DateTime.UtcNow;

            var summaries = await db.Collections
                .AsNoTracking()
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.UpdatedAt)
                .Select(c => new CollectionSummaryResponse(
                    c.Id,
                    c.Name,
                    c.Description,
                    c.Color,
                    c.Flashcards.Count(),
                    c.Flashcards.Count(f => f.NextReview <= now),
                    c.Flashcards.Count(f => f.Interval > 21),
                    c.Flashcards.Count(f => f.Repetitions > 0 && f.Interval <= 21),
                    c.Flashcards.Count(f => f.Repetitions == 0 && f.Lapses == 0),
                    c.CreatedAt,
                    c.UpdatedAt))
                .ToListAsync(ct);

            return Results.Ok(summaries);
        })
        .WithSummary("List collections with card counts and SRS breakdown.");

        group.MapGet("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var collection = await db.Collections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId(), ct);

            return collection is null ? Results.NotFound() : Results.Ok(collection.ToDto());
        })
        .WithSummary("Get collection details by ID.");

        group.MapPost("/", async (
            CreateCollectionRequest req,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var entity = new Collection
            {
                Name = req.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(req.Description) ? null : req.Description.Trim(),
                Color = string.IsNullOrWhiteSpace(req.Color) ? "#6366f1" : req.Color.Trim(),
                UserId = user.GetUserId(),
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Collections.Add(entity);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/collections/{entity.Id}", entity.ToDto());
        })
        .WithValidation<CreateCollectionRequest>()
        .WithSummary("Create a new flashcard collection.");

        group.MapPut("/{id:int}", async (
            int id,
            UpdateCollectionRequest req,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            collection.Name = req.Name.Trim();
            collection.Description = string.IsNullOrWhiteSpace(req.Description) ? null : req.Description.Trim();
            if (!string.IsNullOrWhiteSpace(req.Color))
            {
                collection.Color = req.Color.Trim();
            }
            collection.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            return Results.Ok(collection.ToDto());
        })
        .WithValidation<UpdateCollectionRequest>()
        .WithSummary("Update collection name, description, and accent color.");

        group.MapDelete("/{id:int}", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            db.Collections.Remove(collection);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { message = "Deleted collection and its flashcards." });
        })
        .WithSummary("Delete a collection and cascade-delete its flashcards.");

        group.MapGet("/{id:int}/dashboard", async (int id, AppDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var collection = await db.Collections
                .AsNoTracking()
                .Include(c => c.Flashcards)
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            var allCards = collection.Flashcards;
            var now = DateTime.UtcNow;

            var topTags = allCards
                .SelectMany(f => f.Tags)
                .GroupBy(t => t)
                .Select(g => new TagCountDto(g.Key, g.Count()))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Tag)
                .Take(12)
                .ToList();

            return Results.Ok(new CollectionDashboardResponse(
                collection.Id,
                collection.Name,
                collection.Description,
                collection.Color,
                allCards.Count,
                allCards.Count(f => f.Repetitions == 0 && f.Lapses == 0),
                allCards.Count(f => f.NextReview <= now),
                allCards.Count(f => f.Interval > 21),
                allCards.Count(f => f.Repetitions > 0 && f.Interval <= 21),
                topTags));
        })
        .WithSummary("Get SRS breakdown and top tags for a collection.");

        group.MapGet("/{id:int}/export", async (
            int id,
            string? format,
            AppDbContext db,
            ICardImportExportService importExport,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var collection = await db.Collections
                .AsNoTracking()
                .Include(c => c.Flashcards)
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            var orderedCards = collection.Flashcards.OrderBy(c => c.Id).ToList();
            var fmt = (format ?? "csv").Trim().ToLowerInvariant();
            var safeFileSlug = string.Concat(collection.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            if (string.IsNullOrWhiteSpace(safeFileSlug)) safeFileSlug = $"collection-{id}";

            if (fmt is "anki" or "tsv")
            {
                var ankiText = importExport.ExportToAnkiTsv(orderedCards, collection.Name);
                return Results.File(
                    Encoding.UTF8.GetBytes(ankiText),
                    "text/tab-separated-values; charset=utf-8",
                    $"{safeFileSlug}-anki.txt");
            }

            var csvText = importExport.ExportToCsv(orderedCards);
            return Results.File(
                Encoding.UTF8.GetBytes(csvText),
                "text/csv; charset=utf-8",
                $"{safeFileSlug}.csv");
        })
        .WithSummary("Export collection flashcards as CSV or Anki TSV (.txt).");

        group.MapPost("/{id:int}/import", async (
            int id,
            ImportCardsRequest req,
            AppDbContext db,
            ICardImportExportService importExport,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId(), ct);

            if (collection is null) return Results.NotFound();

            var (parsedRows, skipped, warnings) = importExport.ParseImport(req.Content, req.Format, req.DefaultTags);
            if (parsedRows.Count == 0)
            {
                return Results.BadRequest(new
                {
                    message = "No valid flashcards found to import.",
                    skippedCount = skipped,
                    warnings
                });
            }

            var now = DateTime.UtcNow;
            var entities = parsedRows.Select(r => new Flashcard
            {
                Question = r.Question,
                Answer = r.Answer,
                Hint = r.Hint,
                Explanation = r.Explanation,
                Tags = r.Tags,
                CollectionId = id,
                CreatedAt = now,
                UpdatedAt = now,
                NextReview = now
            }).ToList();

            db.Flashcards.AddRange(entities);
            collection.UpdatedAt = now;
            await db.SaveChangesAsync(ct);

            return Results.Ok(new ImportResultResponse(
                entities.Count,
                skipped,
                warnings,
                entities.Select(e => e.ToDto(collection.Name)).ToList()));
        })
        .WithValidation<ImportCardsRequest>()
        .WithSummary("Bulk import flashcards from CSV or Anki TSV text.");
    }
}
