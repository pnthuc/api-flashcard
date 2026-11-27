using System.Text.Json;
using AiFlashcard.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AiFlashcard.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Flashcard> Flashcards => Set<Flashcard>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var tagsConverter = new ValueConverter<List<string>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => string.IsNullOrWhiteSpace(v)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

        var tagsComparer = new ValueComparer<List<string>>(
            (c1, c2) => (c1 ?? new List<string>()).SequenceEqual(c2 ?? new List<string>()),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList());

        modelBuilder.Entity<Collection>(entity =>
        {
            entity.HasIndex(c => c.UserId);
            entity.Property(c => c.Name).HasMaxLength(100);
            entity.Property(c => c.Description).HasMaxLength(500);
            entity.Property(c => c.Color).HasMaxLength(20);
            entity.HasMany(c => c.Flashcards)
                  .WithOne(f => f.Collection)
                  .HasForeignKey(f => f.CollectionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Flashcard>(entity =>
        {
            entity.HasIndex(f => f.NextReview);
            entity.HasIndex(f => new { f.CollectionId, f.NextReview });
            entity.Property(f => f.Tags)
                  .HasConversion(tagsConverter)
                  .Metadata.SetValueComparer(tagsComparer);
            entity.HasMany(f => f.ReviewLogs)
                  .WithOne(r => r.Flashcard)
                  .HasForeignKey(r => r.FlashcardId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReviewLog>(entity =>
        {
            entity.HasIndex(r => new { r.UserId, r.ReviewedAt });
            entity.HasIndex(r => r.FlashcardId);
            entity.Property(r => r.Algorithm).HasMaxLength(16);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.UserId);
            entity.Property(t => t.TokenHash).HasMaxLength(128);
        });
    }
}
