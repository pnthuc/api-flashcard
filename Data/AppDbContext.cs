using Microsoft.EntityFrameworkCore;
using AiFlashcard.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace AiFlashcard.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) 
    : IdentityDbContext<IdentityUser>(options) 
{
    public DbSet<Flashcard> Flashcards => Set<Flashcard>();
    public DbSet<Collection> Collections => Set<Collection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Flashcard>().HasIndex(f => f.NextReview);
    }
}