using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;

namespace AiFlashcard.Api.Services;

public interface ISrsService
{
    ReviewLog ApplyReview(Flashcard card, string userId, int score, string algorithm = "FSRS", int? durationMs = null, DateTime? nowUtc = null);
    IntervalPreviewDto PreviewIntervals(Flashcard card, string algorithm = "FSRS", DateTime? nowUtc = null);
    (int CurrentStreak, int LongestStreak, List<DailyReviewActivityDto> DailyActivity) ComputeStreakAndActivity(
        IReadOnlyCollection<DateTime> reviewTimestampsUtc,
        DateTime nowUtc,
        int daysWindow = 14);
}

public sealed class SrsService : ISrsService
{
    // Default FSRS-4.5 weights
    private static readonly double[] W =
    [
        0.4072, 1.1829, 3.1262, 15.4722, // w0..w3: initial stability for Again, Hard, Good, Easy
        7.2102, 0.5316, 1.0651, 0.0234,  // w4..w7: difficulty parameters
        1.6160, 0.1544, 1.0824,          // w8..w10: recall stability growth
        1.9813, 0.0953, 0.2975, 2.2042,  // w11..w14: forget stability
        0.2407, 2.9466                   // w15..w16: hard penalty & easy bonus
    ];

    public ReviewLog ApplyReview(
        Flashcard card,
        string userId,
        int score,
        string algorithm = "FSRS",
        int? durationMs = null,
        DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var normalizedAlg = NormalizeAlgorithm(algorithm);
        var intervalBefore = card.Interval;

        if (normalizedAlg == "SM2")
        {
            ApplySm2(card, score, now);
        }
        else
        {
            var fsrsGrade = NormalizeFsrsGrade(score);
            ApplyFsrs(card, fsrsGrade, now);
        }

        card.LastReviewedAt = now;
        card.UpdatedAt = now;

        return new ReviewLog
        {
            FlashcardId = card.Id,
            UserId = userId,
            Rating = score,
            Algorithm = normalizedAlg,
            IntervalBefore = intervalBefore,
            IntervalAfter = card.Interval,
            EaseFactorAfter = Math.Round(card.EaseFactor, 3),
            StabilityAfter = Math.Round(card.Stability, 3),
            DurationMs = durationMs,
            ReviewedAt = now
        };
    }

    public IntervalPreviewDto PreviewIntervals(Flashcard card, string algorithm = "FSRS", DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        var normalizedAlg = NormalizeAlgorithm(algorithm);

        if (normalizedAlg == "SM2")
        {
            var again = Simulate(card, 1, "SM2", now);
            var hard = Simulate(card, 3, "SM2", now);
            var good = Simulate(card, 4, "SM2", now);
            var easy = Simulate(card, 5, "SM2", now);

            return new IntervalPreviewDto(
                again.Interval, FormatInterval(again.Interval, again.NextReview, now),
                hard.Interval, FormatInterval(hard.Interval, hard.NextReview, now),
                good.Interval, FormatInterval(good.Interval, good.NextReview, now),
                easy.Interval, FormatInterval(easy.Interval, easy.NextReview, now));
        }
        else
        {
            var again = Simulate(card, 1, "FSRS", now);
            var hard = Simulate(card, 2, "FSRS", now);
            var good = Simulate(card, 3, "FSRS", now);
            var easy = Simulate(card, 4, "FSRS", now);

            return new IntervalPreviewDto(
                again.Interval, FormatInterval(again.Interval, again.NextReview, now),
                hard.Interval, FormatInterval(hard.Interval, hard.NextReview, now),
                good.Interval, FormatInterval(good.Interval, good.NextReview, now),
                easy.Interval, FormatInterval(easy.Interval, easy.NextReview, now));
        }
    }

    public (int CurrentStreak, int LongestStreak, List<DailyReviewActivityDto> DailyActivity) ComputeStreakAndActivity(
        IReadOnlyCollection<DateTime> reviewTimestampsUtc,
        DateTime nowUtc,
        int daysWindow = 14)
    {
        var today = nowUtc.Date;
        var countsByDay = reviewTimestampsUtc
            .GroupBy(d => d.ToUniversalTime().Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var dailyActivity = new List<DailyReviewActivityDto>(daysWindow);
        for (int i = daysWindow - 1; i >= 0; i--)
        {
            var date = today.AddDays(-i);
            countsByDay.TryGetValue(date, out var count);
            dailyActivity.Add(new DailyReviewActivityDto(date.ToString("yyyy-MM-dd"), count));
        }

        if (countsByDay.Count == 0)
        {
            return (0, 0, dailyActivity);
        }

        var activeDays = countsByDay.Keys.OrderBy(d => d).ToList();
        int longest = 1;
        int running = 1;
        for (int i = 1; i < activeDays.Count; i++)
        {
            if ((activeDays[i] - activeDays[i - 1]).Days == 1)
            {
                running++;
                if (running > longest) longest = running;
            }
            else
            {
                running = 1;
            }
        }

        int current = 0;
        var cursor = countsByDay.ContainsKey(today) ? today : today.AddDays(-1);
        while (countsByDay.ContainsKey(cursor))
        {
            current++;
            cursor = cursor.AddDays(-1);
        }

        return (current, Math.Max(longest, current), dailyActivity);
    }

    private static Flashcard Simulate(Flashcard source, int score, string algorithm, DateTime now)
    {
        var clone = new Flashcard
        {
            Question = source.Question,
            Answer = source.Answer,
            Interval = source.Interval,
            EaseFactor = source.EaseFactor,
            Stability = source.Stability,
            Difficulty = source.Difficulty,
            Repetitions = source.Repetitions,
            Lapses = source.Lapses,
            NextReview = source.NextReview,
            LastReviewedAt = source.LastReviewedAt
        };

        if (algorithm == "SM2")
            ApplySm2(clone, score, now);
        else
            ApplyFsrs(clone, NormalizeFsrsGrade(score), now);

        return clone;
    }

    private static void ApplySm2(Flashcard card, int quality, DateTime now)
    {
        quality = Math.Clamp(quality, 0, 5);

        if (quality < 3)
        {
            if (card.Repetitions > 0)
                card.Lapses++;

            card.Repetitions = 0;
            card.Interval = 1;
            // Gentle penalty on lapse without collapsing EaseFactor below 1.3
            card.EaseFactor = Math.Max(1.3, card.EaseFactor - 0.2);
            card.NextReview = now.AddDays(1);
            return;
        }

        if (card.Repetitions == 0)
        {
            card.Interval = quality == 5 ? 3 : 1;
        }
        else if (card.Repetitions == 1)
        {
            card.Interval = quality == 3 ? 4 : quality == 4 ? 6 : 8;
        }
        else
        {
            var multiplier = quality == 3 ? Math.Max(1.2, card.EaseFactor * 0.85)
                           : quality == 5 ? card.EaseFactor * 1.15
                           : card.EaseFactor;
            card.Interval = Math.Max(card.Interval + 1, (int)Math.Round(card.Interval * multiplier));
        }

        card.Repetitions++;
        card.EaseFactor += 0.1 - (5 - quality) * (0.08 + (5 - quality) * 0.02);
        if (card.EaseFactor < 1.3)
        {
            card.EaseFactor = 1.3;
        }

        card.Stability = Math.Max(card.Stability, card.Interval);
        card.NextReview = now.AddDays(card.Interval);
    }

    private static void ApplyFsrs(Flashcard card, int grade, DateTime now)
    {
        // grade: 1 = Again, 2 = Hard, 3 = Good, 4 = Easy
        bool isFirstReview = card.Stability <= 0 || (card.Repetitions == 0 && card.Lapses == 0);

        if (isFirstReview)
        {
            card.Stability = W[grade - 1];
            card.Difficulty = ClampDifficulty(W[4] - Math.Exp(W[5] * (grade - 1)) + 1.0);

            if (grade == 1)
            {
                card.Repetitions = 0;
                card.Interval = 0;
                card.NextReview = now.AddMinutes(10);
            }
            else
            {
                card.Repetitions = 1;
                card.Interval = grade switch
                {
                    2 => 1,
                    3 => Math.Max(2, (int)Math.Round(card.Stability)),
                    _ => Math.Max(5, (int)Math.Round(card.Stability))
                };
                card.NextReview = now.AddDays(card.Interval);
            }
            return;
        }

        var elapsedDays = card.LastReviewedAt.HasValue
            ? Math.Max(0.1, (now - card.LastReviewedAt.Value).TotalDays)
            : Math.Max(1.0, card.Interval);

        var retrievability = Math.Pow(1.0 + (19.0 / 81.0) * (elapsedDays / Math.Max(0.1, card.Stability)), -0.5);

        // Update Difficulty with mean reversion
        var initialEasyDiff = W[4] - Math.Exp(W[5] * 3.0) + 1.0;
        var nextDiff = card.Difficulty - W[6] * (grade - 3);
        card.Difficulty = ClampDifficulty(W[7] * initialEasyDiff + (1.0 - W[7]) * nextDiff);

        if (grade == 1)
        {
            card.Lapses++;
            card.Repetitions = 0;
            var forgetStability = W[11]
                * Math.Pow(card.Difficulty, -W[12])
                * (Math.Pow(card.Stability + 1.0, W[13]) - 1.0)
                * Math.Exp(W[14] * (1.0 - retrievability));
            card.Stability = Math.Clamp(Math.Min(card.Stability, forgetStability), 0.2, 36500);
            card.Interval = 0;
            card.NextReview = now.AddMinutes(10);
            return;
        }

        var hardPenalty = grade == 2 ? W[15] : 1.0;
        var easyBonus = grade == 4 ? W[16] : 1.0;

        var growth = 1.0 + Math.Exp(W[8])
            * (11.0 - card.Difficulty)
            * Math.Pow(Math.Max(0.1, card.Stability), -W[9])
            * (Math.Exp(W[10] * (1.0 - retrievability)) - 1.0)
            * hardPenalty
            * easyBonus;

        card.Stability = Math.Clamp(card.Stability * growth, 0.5, 36500);
        card.Repetitions++;

        var rawInterval = (int)Math.Round(card.Stability);
        card.Interval = grade switch
        {
            2 => Math.Max(1, Math.Min(rawInterval, Math.Max(1, (int)Math.Round(card.Interval * 1.2) + 1))),
            3 => Math.Max(card.Interval + 1, rawInterval),
            _ => Math.Max(card.Interval + 2, rawInterval)
        };
        card.NextReview = now.AddDays(card.Interval);
    }

    private static double ClampDifficulty(double d) => Math.Clamp(d, 1.0, 10.0);

    private static string NormalizeAlgorithm(string? algorithm)
        => string.Equals(algorithm, "SM2", StringComparison.OrdinalIgnoreCase) ? "SM2" : "FSRS";

    private static int NormalizeFsrsGrade(int score)
        => score <= 1 ? 1 : score >= 4 ? (score == 5 ? 4 : score) : score;

    private static string FormatInterval(int days, DateTime nextReview, DateTime now)
    {
        if (days <= 0)
        {
            var mins = Math.Max(1, (int)Math.Round((nextReview - now).TotalMinutes));
            return $"{mins}m";
        }
        if (days < 30) return $"{days}d";
        if (days < 365) return $"{Math.Round(days / 30.0, 1):0.#}mo";
        return $"{Math.Round(days / 365.0, 1):0.#}y";
    }
}
