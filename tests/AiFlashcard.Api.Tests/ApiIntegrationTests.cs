using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AiFlashcard.Api.Data;
using AiFlashcard.Api.Dtos;
using AiFlashcard.Api.Models;
using AiFlashcard.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace AiFlashcard.Api.Tests;

public sealed class FakeAiFlashcardService : IAiFlashcardService
{
    public bool IsConfigured => true;
    public string ActiveModel => "gemini-4-hydrogen";

    public Task<List<AiGeneratedCardItem>> GenerateCardsAsync(AiGenerateCardsRequest request, CancellationToken ct = default)
    {
        var count = Math.Clamp(request.Count, 1, 10);
        var subject = request.Topic ?? "Document Summary";
        var items = Enumerable.Range(1, count)
            .Select(i => new AiGeneratedCardItem(
                $"{subject} - Question {i}?",
                $"Answer {i} ({request.Difficulty})",
                $"Hint {i}",
                $"Explanation {i} in {request.Language}",
                ["ai", subject.ToLowerInvariant().Replace(' ', '-')]))
            .ToList();

        return Task.FromResult(items);
    }

    public Task<AiExplainResponse> ExplainCardAsync(Flashcard card, string language = "vi", CancellationToken ct = default)
    {
        return Task.FromResult(new AiExplainResponse(
            $"Giải thích chi tiết cho: {card.Question}",
            $"Mẹo nhớ nhanh cho {card.Answer}",
            "Ví dụ thực tế minh họa",
            ["Ý chính 1", "Ý chính 2"],
            false));
    }
}

public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"AiFlashcardTests_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_dbName));

            services.RemoveAll<IAiFlashcardService>();
            services.AddSingleton<IAiFlashcardService, FakeAiFlashcardService>();
        });
    }
}

public class ApiIntegrationTests
{
    [Fact]
    public async Task FullLifecycle_Auth_Collections_Flashcards_Study_ImportExport_And_Ai_WorksEndToEnd()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        // 1. Register & receive JWT + RefreshToken
        var regResp = await client.PostAsJsonAsync("/auth/register", new RegisterRequest("thuc@example.com", "secret123"));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode);
        var auth = await regResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.Token));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));

        // 2. Refresh token rotation
        var refreshResp = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequest(auth.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var rotatedAuth = await refreshResp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(rotatedAuth);
        Assert.NotEqual(auth.RefreshToken, rotatedAuth!.RefreshToken);

        // Old refresh token is now revoked
        var replayOldResp = await client.PostAsJsonAsync("/auth/refresh", new RefreshTokenRequest(auth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, replayOldResp.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", rotatedAuth.Token);

        // 3. Create & Update Collection (verifying Description & Color persist!)
        var createColResp = await client.PostAsJsonAsync("/collections",
            new CreateCollectionRequest("Hệ điều hành", "Ôn thi cuối kỳ xv6", "#10b981"));
        Assert.Equal(HttpStatusCode.Created, createColResp.StatusCode);
        var col = await createColResp.Content.ReadFromJsonAsync<CollectionResponse>();
        Assert.NotNull(col);
        Assert.Equal("Ôn thi cuối kỳ xv6", col!.Description);

        var updateColResp = await client.PutAsJsonAsync($"/collections/{col.Id}",
            new UpdateCollectionRequest("Hệ điều hành CSC10007", "Đã cập nhật mô tả", "#0ea5e9"));
        Assert.Equal(HttpStatusCode.OK, updateColResp.StatusCode);
        var updatedCol = await updateColResp.Content.ReadFromJsonAsync<CollectionResponse>();
        Assert.Equal("Đã cập nhật mô tả", updatedCol!.Description);
        Assert.Equal("#0ea5e9", updatedCol.Color);

        // 4. Flashcard validation (empty question returns 400 ValidationProblem, NOT 500 DI crash!)
        var badCardResp = await client.PostAsJsonAsync($"/collections/{col.Id}/flashcards",
            new CreateFlashcardRequest("", "Some answer"));
        Assert.Equal(HttpStatusCode.BadRequest, badCardResp.StatusCode);

        // 5. Create & Update Flashcard with Tags
        var createCardResp = await client.PostAsJsonAsync($"/collections/{col.Id}/flashcards",
            new CreateFlashcardRequest(
                "fork() trong xv6 trả về gì ở tiến trình con?",
                "Trả về 0 ở tiến trình con và PID của con ở tiến trình cha.",
                "Nhớ quy ước POSIX",
                null,
                ["xv6", "process"]));
        Assert.Equal(HttpStatusCode.Created, createCardResp.StatusCode);
        var card = await createCardResp.Content.ReadFromJsonAsync<FlashcardResponse>();
        Assert.NotNull(card);
        Assert.Contains("xv6", card!.Tags);

        var updateCardResp = await client.PutAsJsonAsync($"/collections/{col.Id}/flashcards/{card.Id}",
            new UpdateFlashcardRequest(
                card.Question,
                card.Answer,
                "Gợi ý đã cập nhật",
                "Giải thích bổ sung",
                ["xv6", "syscall"]));
        Assert.Equal(HttpStatusCode.OK, updateCardResp.StatusCode);

        // 6. AI Generate (both JSON body & legacy ?topic= query param) & AI Explain
        var aiGenResp = await client.PostAsJsonAsync($"/collections/{col.Id}/generate",
            new AiGenerateCardsRequest(Topic: "Virtual Memory", Count: 3, Difficulty: "advanced", Language: "vi"));
        Assert.Equal(HttpStatusCode.OK, aiGenResp.StatusCode);
        var aiCards = await aiGenResp.Content.ReadFromJsonAsync<List<FlashcardResponse>>();
        Assert.Equal(3, aiCards!.Count);

        var explainResp = await client.PostAsJsonAsync($"/flashcards/{card.Id}/explain",
            new AiExplainCardRequest(Language: "vi", SaveExplanation: true));
        Assert.Equal(HttpStatusCode.OK, explainResp.StatusCode);
        var explained = await explainResp.Content.ReadFromJsonAsync<AiExplainResponse>();
        Assert.True(explained!.Saved);

        // 7. Study Queue & Review (FSRS) & Streak Stats
        var studyQueue = await client.GetFromJsonAsync<List<StudyCardResponse>>($"/collections/{col.Id}/study");
        Assert.Equal(4, studyQueue!.Count);

        var reviewResp = await client.PostAsJsonAsync($"/flashcards/{card.Id}/review",
            new ReviewRequest(Rating: 3, Algorithm: "FSRS", DurationMs: 3200));
        Assert.Equal(HttpStatusCode.OK, reviewResp.StatusCode);
        var reviewResult = await reviewResp.Content.ReadFromJsonAsync<ReviewResponse>();
        Assert.True(reviewResult!.Interval >= 2);

        var stats = await client.GetFromJsonAsync<DashboardStatsResponse>("/dashboard/stats");
        Assert.NotNull(stats);
        Assert.Equal(1, stats!.TotalCollections);
        Assert.Equal(4, stats.TotalCards);
        Assert.Equal(1, stats.ReviewedToday);
        Assert.Equal(1, stats.CurrentStreak);

        // 8. Export & Import CSV
        var exportResp = await client.GetAsync($"/collections/{col.Id}/export?format=csv");
        Assert.Equal(HttpStatusCode.OK, exportResp.StatusCode);
        var csvText = await exportResp.Content.ReadAsStringAsync();
        Assert.Contains("fork() trong xv6", csvText);

        var importResp = await client.PostAsJsonAsync($"/collections/{col.Id}/import",
            new ImportCardsRequest("Deadlock là gì?,Các tiến trình chờ tài nguyên vòng tròn,4 điều kiện Coffman,,concurrency", "csv"));
        Assert.Equal(HttpStatusCode.OK, importResp.StatusCode);
        var importResult = await importResp.Content.ReadFromJsonAsync<ImportResultResponse>();
        Assert.Equal(1, importResult!.ImportedCount);
    }
}
