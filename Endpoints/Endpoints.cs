using AiFlashcard.Api.Data;
using AiFlashcard.Api.Models;
using AiFlashcard.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace AiFlashcard.Api.Endpoints;

public static class UserExtensions
{
    public static string GetUserId(this ClaimsPrincipal user) 
        => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}

public static class Endpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/register", async (RegisterRequest req, UserManager<IdentityUser> userManager) =>
        {
            var user = new IdentityUser { UserName = req.Email, Email = req.Email };
            var result = await userManager.CreateAsync(user, req.Password);

            if (!result.Succeeded) 
            {
                var errors = result.Errors
                    .ToDictionary(e => e.Code, e => new[] { e.Description });

                return Results.ValidationProblem(errors);
            }
            return Results.Ok(new { message = "Successfully registered." });
        });

        app.MapPost("/auth/login", async (LoginRequest req, UserManager<IdentityUser> userManager, IConfiguration config) =>
        {
            var user = await userManager.FindByEmailAsync(req.Email);
            if (user == null || !await userManager.CheckPasswordAsync(user, req.Password))
            {
                return Results.Unauthorized();
            }

            var authClaims = new List<Claim>
            {
                new(ClaimTypes.Name, user.Email!),
                new(ClaimTypes.NameIdentifier, user.Id), 
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            };

            var authSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
            var credentials = new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: config["Jwt:Issuer"],
                audience: config["Jwt:Audience"],
                expires: DateTime.Now.AddHours(3),
                claims: authClaims,
                signingCredentials: credentials 
            );

            return Results.Ok(new AuthResponse(new JwtSecurityTokenHandler().WriteToken(token), user.Email!));
        });
    }

    public static void MapApiEndpoints(this WebApplication app)
    {
        app.MapGet("/dashboard/stats", async (AppDbContext db, ClaimsPrincipal user) =>
        {
            var userId = user.GetUserId();
            var now = DateTime.UtcNow;

            var totalCollections = await db.Collections
                .CountAsync(c => c.UserId == userId);

            var userCards = db.Flashcards
                .Where(f => f.Collection!.UserId == userId);

            var totalCards = await userCards.CountAsync();

            var dueToday = await userCards
                .CountAsync(f => f.NextReview <= now);

            var mastered = await userCards
                .CountAsync(f => f.Interval > 21);

            return Results.Ok(new DashboardStats(
                totalCollections, 
                totalCards, 
                dueToday, 
                mastered
            ));
        }).RequireAuthorization();
        
        var collections = app.MapGroup("/collections").RequireAuthorization();

        collections.MapGet("/", async (AppDbContext db, ClaimsPrincipal user) => 
            Results.Ok(await db.Collections.Where(c => c.UserId == user.GetUserId()).ToListAsync()));

        collections.MapGet("/with-count", async (AppDbContext db, ClaimsPrincipal user) => 
        {
            var userId = user.GetUserId();
            var now = DateTime.UtcNow;
            return Results.Ok(await db.Collections.Where(c => c.UserId == userId)
                .Select(c => new 
                { 
                    c.Id, c.Name, 
                    TotalCount = db.Flashcards.Count(f => f.CollectionId == c.Id),
                    DueTodayCount = db.Flashcards.Count(f => f.CollectionId == c.Id && f.NextReview <= now)
                }).ToListAsync());
        });

        collections.MapGet("/{id}", async (int id, AppDbContext db, ClaimsPrincipal user) => 
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId());

            return collection == null ? Results.NotFound() : Results.Ok(collection);
        });

        collections.MapPost("/", async (AppDbContext db, Collection newCollection, IValidator<Collection> validator, ClaimsPrincipal user) => 
        {
            newCollection.UserId = user.GetUserId();
            var validationResult = await validator.ValidateAsync(newCollection);
            if (!validationResult.IsValid) 
                return Results.ValidationProblem(validationResult.ToDictionary());
            db.Collections.Add(newCollection);
            await db.SaveChangesAsync();
            return Results.Created($"/collections/{newCollection.Id}", newCollection);
        });

        collections.MapPut("/{id}", async (int id, Collection updatedCollection, AppDbContext db, ClaimsPrincipal user, IValidator<Collection> validator) => 
        {
            var validationResult = await validator.ValidateAsync(updatedCollection);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId());
            
            if (collection == null) return Results.NotFound();

            collection.Name = updatedCollection.Name;
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Updated successfully", data = collection });
        });

        collections.MapDelete("/{id}", async (int id, AppDbContext db, ClaimsPrincipal user) => 
        {
            var collection = await db.Collections
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId());

            if (collection == null) return Results.NotFound();

            db.Collections.Remove(collection);
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Deleted collection and its flashcards." });
        });

        // --- DASHBOARD & STUDY ---
        collections.MapGet("/{id}/dashboard", async (int id, AppDbContext db, ClaimsPrincipal user) => 
        {
            var collection = await db.Collections
                .Include(c => c.Flashcards) 
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == user.GetUserId());

            if (collection == null) return Results.NotFound();
            
            var allCards = collection.Flashcards;
            var now = DateTime.UtcNow;
            
            return Results.Ok(new {
                CollectionName = collection.Name, 
                TotalCards = allCards.Count,
                NewCards = allCards.Count(f => f.Repetitions == 0),
                DueToday = allCards.Count(f => f.NextReview <= now),
                MasteredCards = allCards.Count(f => f.Interval > 21),
                LearningCards = allCards.Count(f => f.Repetitions > 0 && f.Interval <= 21)
            });
        });

        collections.MapGet("/{collectionId}/study", async (int collectionId, AppDbContext db, ClaimsPrincipal user) => 
        {
            var userId = user.GetUserId();
            var today = DateTime.UtcNow;

            var cards = await db.Flashcards
                .Where(f => f.CollectionId == collectionId && 
                            f.Collection!.UserId == userId && 
                            f.NextReview <= today)
                .ToListAsync();

            return Results.Ok(cards.Select(c => new FlashcardResponse(c.Id, c.Question, c.Answer, c.Hint, c.CollectionId)));
        });

        var collectionCards = collections.MapGroup("/{collectionId}/flashcards");

        collectionCards.MapGet("/", async (int collectionId, AppDbContext db, ClaimsPrincipal user) => 
        {
            var userId = user.GetUserId();
            var cards = await db.Flashcards
                .Where(f => f.CollectionId == collectionId && f.Collection!.UserId == userId)
                .ToListAsync();
            return Results.Ok(cards.Select(c => new FlashcardResponse(c.Id, c.Question, c.Answer, c.Hint, c.CollectionId)));
        });

        collectionCards.MapPost("/", async (int collectionId, AppDbContext db, CreateFlashcardRequest req, ClaimsPrincipal user, IValidator<CreateFlashcardRequest> validator) => 
        {
            var validationResult = await validator.ValidateAsync(req);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            if (!await db.Collections.AnyAsync(c => c.Id == collectionId && c.UserId == user.GetUserId())) 
                return Results.NotFound();

            var newCard = new Flashcard { 
                Question = req.Question, Answer = req.Answer, Hint = req.Hint, 
                CollectionId = collectionId 
            };
            db.Flashcards.Add(newCard); 
            await db.SaveChangesAsync(); 
            return Results.Created($"/collections/{collectionId}/flashcards/{newCard.Id}", newCard);
        });

        collectionCards.MapPut("/{id}", async (int collectionId, int id, UpdateFlashcardRequest req, AppDbContext db, ClaimsPrincipal user, IValidator<UpdateFlashcardRequest> validator) => 
        {
            var validationResult = await validator.ValidateAsync(req);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var card = await db.Flashcards.FirstOrDefaultAsync(f => 
                f.Id == id && 
                f.CollectionId == collectionId && 
                f.Collection!.UserId == user.GetUserId());            
            
            if (card == null) return Results.NotFound();

            card.Question = req.Question; 
            card.Answer = req.Answer; 
            card.Hint = req.Hint;
            
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Updated successfully" });
        });

        collectionCards.MapDelete("/{id}", async (int collectionId, int id, AppDbContext db, ClaimsPrincipal user) => 
        {
            var card = await db.Flashcards.FirstOrDefaultAsync(f => 
                f.Id == id && 
                f.CollectionId == collectionId &&
                f.Collection!.UserId == user.GetUserId());            
            if (card == null) return Results.NotFound();

            db.Flashcards.Remove(card);
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        collections.MapPost("/{collectionId}/generate", async (int collectionId, string topic, AppDbContext db, IConfiguration config, HttpClient http, ClaimsPrincipal user) => 
        {
            if (!await db.Collections.AnyAsync(c => c.Id == collectionId && c.UserId == user.GetUserId())) return Results.NotFound();

            var apiKey = config["Gemini:ApiKey"];
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-flash-latest:generateContent?key={apiKey}";
            var requestBody = new { 
                contents = new[] { new { parts = new[] { new { text = $"Tạo 5 câu hỏi flashcard về chủ đề '{topic}'. Trả về JSON mảng object: question, answer, hint. Không giải thích." } } } },
                generationConfig = new { response_mime_type = "application/json" } 
            };

            var response = await http.PostAsJsonAsync(url, requestBody);
            if (!response.IsSuccessStatusCode) return Results.BadRequest("Google API Error");

            var result = await response.Content.ReadFromJsonAsync<GeminiResponse>(JsonOptions);
            var aiText = result?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
            
            if (string.IsNullOrEmpty(aiText)) return Results.BadRequest("Null response from AI.");

            var generatedCards = JsonSerializer.Deserialize<List<Flashcard>>(aiText, JsonOptions);
            
            if (generatedCards == null) return Results.BadRequest("Invalid AI JSON format.");

            generatedCards.ForEach(c => { 
                c.CollectionId = collectionId; 
                db.Flashcards.Add(c); 
            });
            
            await db.SaveChangesAsync();
            
            return Results.Ok(generatedCards.Select(c => new FlashcardResponse(c.Id, c.Question, c.Answer, c.Hint, c.CollectionId)));
        });

        var flashcards = app.MapGroup("/flashcards").RequireAuthorization();

        flashcards.MapGet("/{id}", async (int id, AppDbContext db, ClaimsPrincipal user) => 
        {
            var card = await db.Flashcards.FirstOrDefaultAsync(f => f.Id == id && f.Collection!.UserId == user.GetUserId());
            return card == null ? Results.NotFound() : Results.Ok(new FlashcardResponse(card.Id, card.Question, card.Answer, card.Hint, card.CollectionId));
        });

        flashcards.MapPost("/{id}/review", async (int id, ReviewRequest req, AppDbContext db, ClaimsPrincipal user, IValidator<ReviewRequest> validator) => 
        {
            var validationResult = await validator.ValidateAsync(req);
            if (!validationResult.IsValid) 
                return Results.ValidationProblem(validationResult.ToDictionary()); 

            var card = await db.Flashcards.FirstOrDefaultAsync(f => f.Id == id && f.Collection!.UserId == user.GetUserId());
            if (card == null) return Results.NotFound();

            Helper.UpdateSRS(card, req.Quality);
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "Reviewed.", nextReview = card.NextReview });
        });
    }
}
