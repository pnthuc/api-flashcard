using AiFlashcard.Api.Models;
using AiFlashcard.Api.Services;
using Xunit;

namespace AiFlashcard.Api.Tests;

public class SrsServiceTests
{
    private readonly SrsService _srs = new();

    [Fact]
    public void Fsrs_PreviewIntervals_NewCard_ProducesMonotonicIntervals()
    {
        var now = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc);
        var card = new Flashcard { Question = "Q", Answer = "A" };

        var preview = _srs.PreviewIntervals(card, "FSRS", now);

        Assert.Equal(0, preview.AgainDays);
        Assert.Equal("10m", preview.AgainLabel);
        Assert.True(preview.HardDays >= 1);
        Assert.True(preview.GoodDays > preview.HardDays);
        Assert.True(preview.EasyDays > preview.GoodDays);
    }

    [Fact]
    public void Fsrs_RepeatedGoodReviews_IncreasesStabilityAndInterval()
    {
        var t0 = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc);
        var card = new Flashcard { Id = 10, Question = "What is TCP?", Answer = "Transmission Control Protocol" };

        var log1 = _srs.ApplyReview(card, "user-1", 3, "FSRS", 2500, t0);
        Assert.Equal(1, card.Repetitions);
        Assert.True(card.Interval >= 2);
        Assert.Equal(card.Interval, log1.IntervalAfter);

        var t1 = t0.AddDays(card.Interval);
        var firstInterval = card.Interval;
        var firstStability = card.Stability;

        _srs.ApplyReview(card, "user-1", 3, "FSRS", 1800, t1);
        Assert.Equal(2, card.Repetitions);
        Assert.True(card.Stability > firstStability);
        Assert.True(card.Interval > firstInterval);

        // Lapse on Again resets repetitions and increments Lapses
        var t2 = t1.AddDays(card.Interval);
        _srs.ApplyReview(card, "user-1", 1, "FSRS", 4000, t2);
        Assert.Equal(0, card.Repetitions);
        Assert.Equal(1, card.Lapses);
        Assert.Equal(0, card.Interval);
    }

    [Fact]
    public void Sm2_ProgressionAndEaseFactorFloor_WorksAccurately()
    {
        var now = new DateTime(2026, 11, 18, 0, 0, 0, DateTimeKind.Utc);
        var card = new Flashcard { Question = "Q", Answer = "A" };

        _srs.ApplyReview(card, "u1", 4, "SM2", null, now);
        Assert.Equal(1, card.Repetitions);
        Assert.Equal(1, card.Interval);

        _srs.ApplyReview(card, "u1", 4, "SM2", null, now.AddDays(1));
        Assert.Equal(2, card.Repetitions);
        Assert.Equal(6, card.Interval);

        _srs.ApplyReview(card, "u1", 5, "SM2", null, now.AddDays(7));
        Assert.Equal(3, card.Repetitions);
        Assert.True(card.Interval > 6);

        // Repeated failures never drop EaseFactor below 1.3
        for (int i = 0; i < 10; i++)
        {
            _srs.ApplyReview(card, "u1", 1, "SM2", null, now.AddDays(10 + i));
        }

        Assert.Equal(1.3, card.EaseFactor, precision: 3);
        Assert.Equal(0, card.Repetitions);
        Assert.Equal(1, card.Interval);
    }

    [Fact]
    public void ComputeStreakAndActivity_CalculatesCurrentAndLongestStreak()
    {
        var now = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
        var timestamps = new List<DateTime>
        {
            // Earlier 4-day streak (Nov 5..8)
            new(2026, 11, 5, 10, 0, 0, DateTimeKind.Utc),
            new(2026, 11, 6, 10, 0, 0, DateTimeKind.Utc),
            new(2026, 11, 7, 10, 0, 0, DateTimeKind.Utc),
            new(2026, 11, 8, 10, 0, 0, DateTimeKind.Utc),
            // Current 3-day streak (Nov 16..18)
            new(2026, 11, 16, 9, 0, 0, DateTimeKind.Utc),
            new(2026, 11, 17, 9, 0, 0, DateTimeKind.Utc),
            new(2026, 11, 18, 9, 0, 0, DateTimeKind.Utc),
            new(2026, 11, 18, 11, 0, 0, DateTimeKind.Utc)
        };

        var (current, longest, activity) = _srs.ComputeStreakAndActivity(timestamps, now, 14);

        Assert.Equal(3, current);
        Assert.Equal(4, longest);
        Assert.Equal(14, activity.Count);
        Assert.Equal(2, activity[^1].Count);
    }
}
