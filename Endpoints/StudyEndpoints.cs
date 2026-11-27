using System.Security.Claims;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Services;
using AiFlashcard.Api.Validators;
using Microsoft.EntityFrameworkCore;

namespace AiFlashcard.Api.Endpoints;

public static class StudyEndpoints
{
    public static void MapStudyEndpoints(this WebApplication app)
    {
        app.MapGet("/dashboard/stats", async (
            AppDbContext db,
            ISrsService srsService,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var now = DateTime.UtcNow;

            var totalCollections = await db.Collections
                .CountAsync(c => c.UserId == userId, ct);

            var userCards = db.Flashcards
                .Where(f => f.Collection!.UserId == userId);

            var totalCards = await userCards.CountAsync(ct);
            var dueToday = await userCards.CountAsync(f => f.NextReview <= now, ct);
            var mastered = await userCards.CountAsync(f => f.Interval > 21, ct);
            var learning = await userCards.CountAsync(f => f.Repetitions > 0 && f.Interval <= 21, ct);
            var newCards = await userCards.CountAsync(f => f.Repetitions == 0 && f.Lapses == 0, ct);

            var reviewDates = await db.ReviewLogs
                .AsNoTracking()
                .Where(r => r.UserId == userId)
                .Select(r => r.ReviewedAt)
                .ToListAsync(ct);

            var todayStart = now.Date;
            var reviewedToday = reviewDates.Count(d => d.ToUniversalTime().Date == todayStart);
            var (currentStreak, longestStreak, dailyActivity) = srsService.ComputeStreakAndActivity(reviewDates, now, 14);

            return Results.Ok(new DashboardStatsResponse(
                totalCollections,
                totalCards,
                dueToday,
                mastered,
                learning,
                newCards,
                reviewedToday,
                currentStreak,
                longestStreak,
                dailyActivity));
        })
        .WithTags("Study & SRS")
        .RequireAuthorization()
        .WithSummary("Get overall dashboard statistics, review streak, and 14-day study activity.");

        app.MapGet("/study/due", async (
            int? limit,
            string? tag,
            AppDbContext db,
            ISrsService srsService,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var now = DateTime.UtcNow;
            var cap = Math.Clamp(limit ?? 50, 1, 200);

            var cards = await db.Flashcards
                .AsNoTracking()
                .Include(f => f.Collection)
                .Where(f => f.Collection!.UserId == userId && f.NextReview <= now)
                .OrderBy(f => f.NextReview)
                .Take(cap)
                .ToListAsync(ct);

            if (!string.IsNullOrWhiteSpace(tag))
            {
                var normalized = tag.Trim().ToLowerInvariant();
                cards = cards.Where(c => c.Tags.Any(t => t.Equals(normalized, StringComparison.OrdinalIgnoreCase))).ToList();
            }

            var studyQueue = cards.Select(c => new StudyCardResponse(
                c.Id,
                c.Question,
                c.Answer,
                c.Hint,
                c.Explanation,
                c.Tags,
                c.CollectionId,
                c.Collection?.Name ?? string.Empty,
                c.Collection?.Color ?? "#6366f1",
                c.Interval,
                c.Repetitions,
                c.Lapses,
                c.NextReview,
                srsService.PreviewIntervals(c, "FSRS", now),
                srsService.PreviewIntervals(c, "SM2", now)));

            return Results.Ok(studyQueue);
        })
        .WithTags("Study & SRS")
        .RequireAuthorization()
        .WithSummary("Get due flashcards across all collections with FSRS & SM-2 interval previews.");

        app.MapGet("/collections/{collectionId:int}/study", async (
            int collectionId,
            int? limit,
            bool? cramAll,
            string? tag,
            AppDbContext db,
            ISrsService srsService,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var collection = await db.Collections
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == collectionId && c.UserId == userId, ct);

            if (collection is null) return Results.NotFound();

            var now = DateTime.UtcNow;
            var cap = Math.Clamp(limit ?? 100, 1, 300);

            var query = db.Flashcards
                .AsNoTracking()
                .Where(f => f.CollectionId == collectionId);

            if (cramAll != true)
            {
                query = query.Where(f => f.NextReview <= now);
            }

            var cards = await query
                .OrderBy(f => f.NextReview)
                .Take(cap)
                .ToListAsync(ct);

            if (!string.IsNullOrWhiteSpace(tag))
            {
                var normalized = tag.Trim().ToLowerInvariant();
                cards = cards.Where(c => c.Tags.Any(t => t.Equals(normalized, StringComparison.OrdinalIgnoreCase))).ToList();
            }

            var studyQueue = cards.Select(c => new StudyCardResponse(
                c.Id,
                c.Question,
                c.Answer,
                c.Hint,
                c.Explanation,
                c.Tags,
                c.CollectionId,
                collection.Name,
                collection.Color,
                c.Interval,
                c.Repetitions,
                c.Lapses,
                c.NextReview,
                srsService.PreviewIntervals(c, "FSRS", now),
                srsService.PreviewIntervals(c, "SM2", now)));

            return Results.Ok(studyQueue);
        })
        .WithTags("Study & SRS")
        .RequireAuthorization()
        .WithSummary("Get due flashcards (or cram mode) for a specific collection with interval previews.");

        app.MapPost("/flashcards/{id:int}/review", async (
            int id,
            ReviewRequest req,
            AppDbContext db,
            ISrsService srsService,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var card = await db.Flashcards
                .FirstOrDefaultAsync(f => f.Id == id && f.Collection!.UserId == userId, ct);

            if (card is null) return Results.NotFound();

            var log = srsService.ApplyReview(card, userId, req.EffectiveScore, req.Algorithm, req.DurationMs);
            db.ReviewLogs.Add(log);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new ReviewResponse(
                "Reviewed.",
                card.Id,
                log.Algorithm,
                card.Interval,
                Math.Round(card.EaseFactor, 2),
                Math.Round(card.Stability, 2),
                Math.Round(card.Difficulty, 2),
                card.Repetitions,
                card.Lapses,
                card.NextReview));
        })
        .WithTags("Study & SRS")
        .RequireAuthorization()
        .WithValidation<ReviewRequest>()
        .WithSummary("Submit a flashcard review using FSRS or SM-2 and log study history.");

        app.MapPost("/flashcards/{id:int}/reset", async (
            int id,
            AppDbContext db,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var card = await db.Flashcards
                .Include(f => f.Collection)
                .FirstOrDefaultAsync(f => f.Id == id && f.Collection!.UserId == user.GetUserId(), ct);

            if (card is null) return Results.NotFound();

            var now = DateTime.UtcNow;
            card.Interval = 0;
            card.EaseFactor = 2.5;
            card.Stability = 0;
            card.Difficulty = 5.0;
            card.Repetitions = 0;
            card.Lapses = 0;
            card.NextReview = now;
            card.LastReviewedAt = null;
            card.UpdatedAt = now;

            await db.SaveChangesAsync(ct);
            return Results.Ok(card.ToDto(card.Collection?.Name));
        })
        .WithTags("Study & SRS")
        .RequireAuthorization()
        .WithSummary("Reset SRS progress of a flashcard back to New.");
    }
}
