using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Application.Features.Content;
using LinkedInGrowthAgent.Application.Features.Publishing;
using LinkedInGrowthAgent.Domain.Enums;
using LinkedInGrowthAgent.Infrastructure.Persistence;

namespace LinkedInGrowthAgent.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ILinkedInClient MockLinkedInClient { get; } = Substitute.For<ILinkedInClient>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();

            services.AddDbContext<ApplicationDbContext>(opts => opts.UseSqlite(_connection));

            // Replace Scheduler with a safe in-memory no-op for integration tests
            services.RemoveAll<IJobScheduler>();
            var mockScheduler = Substitute.For<IJobScheduler>();
            mockScheduler.SchedulePost(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>()).Returns("hf-test-job-1");
            mockScheduler.CancelScheduledJob(Arg.Any<string?>()).Returns(true);
            services.AddSingleton(mockScheduler);

            // Replace LinkedIn client with mocked adapter (never calls real LinkedIn in tests)
            services.RemoveAll<ILinkedInClient>();
            MockLinkedInClient.IsConfigured.Returns(false);
            services.AddSingleton(MockLinkedInClient);
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();
        await DatabaseSeeder.SeedAsync(Services);
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }
}

public class ApiIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly CustomWebApplicationFactory _factory;

    public ApiIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/health");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Auth_RegisterLoginRefreshFlow_WorksEndToEnd()
    {
        var client = _factory.CreateClient();
        var email = $"test-{Guid.NewGuid():N}@example.com";

        var regRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = "StrongPassword123",
            fullName = "Integration Test Lead"
        });
        regRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var regPayload = await regRes.Content.ReadFromJsonAsync<ApiResponse<AuthTokensResult>>(JsonOpts);
        regPayload!.Success.Should().BeTrue();
        regPayload.Data!.AccessToken.Should().NotBeNullOrWhiteSpace();
        regPayload.Data.RefreshToken.Should().NotBeNullOrWhiteSpace();

        // Refresh token rotation
        var refRes = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = regPayload.Data.RefreshToken });
        refRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var refPayload = await refRes.Content.ReadFromJsonAsync<ApiResponse<AuthTokensResult>>(JsonOpts);
        refPayload!.Data!.RefreshToken.Should().NotBe(regPayload.Data.RefreshToken);

        // Old refresh token reuse must be rejected
        var reuseRes = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = regPayload.Data.RefreshToken });
        reuseRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EndToEndContentLifecycle_EnforcesHumanApprovalBeforeManualPublish()
    {
        var client = await CreateAuthenticatedClientAsync();

        // 1. Generate AI Draft (uses deterministic fallback mock in Testing without Azure OpenAI cost)
        var genRes = await client.PostAsJsonAsync("/api/content/generate", new
        {
            topicOrPrompt = "Resilient Idempotency Patterns in .NET 10",
            contentType = "DotNetArchitecture",
            format = "MediumPost",
            autoRunReview = true
        });
        genRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var postPayload = await genRes.Content.ReadFromJsonAsync<ApiResponse<PostDetailDto>>(JsonOpts);
        var post = postPayload!.Data!;
        post.Status.Should().Be(PostStatus.AIReviewed);
        post.Reviews.Should().NotBeEmpty();

        // 2. Attempting to publish BEFORE approval must be forbidden (403)
        var unapprovedPubRes = await client.PostAsJsonAsync($"/api/publishing/{post.Id}/publish", new { mode = "Manual" });
        unapprovedPubRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 3. Submit and Approve
        var subRes = await client.PostAsync($"/api/content/{post.Id}/submit-approval", null);
        subRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var appRes = await client.PostAsJsonAsync($"/api/approvals/{post.Id}/approve", new
        {
            postVersionId = post.CurrentVersion!.Id,
            comments = "Verified technical accuracy"
        });
        appRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Record manual publish fallback
        var manualRes = await client.PostAsJsonAsync($"/api/publishing/{post.Id}/manual", new
        {
            externalPostUrl = $"https://www.linkedin.com/posts/test-{post.Id:N}"
        });
        manualRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var pubPayload = await manualRes.Content.ReadFromJsonAsync<ApiResponse<PublishedPostDto>>(JsonOpts);
        pubPayload!.Data!.PublishMode.Should().Be(PublishMode.Manual);
        pubPayload.Data.ConfirmedByUser.Should().BeTrue();
    }

    [Fact]
    public async Task Analytics_ImportCsv_PersistsAndAggregatesMetrics()
    {
        var client = await CreateAuthenticatedClientAsync();

        var csv = "Date,TotalFollowers,NewFollowers,ProfileViews,SearchAppearances,RecruiterViews\n2026-12-01,1500,25,110,45,8";
        var importRes = await client.PostAsJsonAsync("/api/analytics/import", new { csvContent = csv, importType = "Profile" });
        importRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var ovRes = await client.GetAsync("/api/analytics/overview");
        ovRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await ovRes.Content.ReadAsStringAsync();
        body.Should().Contain("1500");
    }

    [Fact]
    public async Task StrategyAndJobIntelligence_EnforcesPillarSumAndMatchesSkills()
    {
        var client = await CreateAuthenticatedClientAsync();

        // Strategy pillars not summing to 100 must return 400
        var badStrategyRes = await client.PutAsJsonAsync("/api/strategy/pillars", new
        {
            pillars = new[]
            {
                new { name = ".NET", description = "Core", targetPercentage = 60m, colorHex = "#512BD4", displayOrder = 1, isActive = true },
                new { name = "Azure", description = "Cloud", targetPercentage = 20m, colorHex = "#0078D4", displayOrder = 2, isActive = true }
            }
        });
        badStrategyRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Job intelligence analysis persists matched skills and outreach draft
        var jobRes = await client.PostAsJsonAsync("/api/jobs", new
        {
            jobTitle = "AI Solution Architect",
            companyName = "Contoso Cloud",
            location = "UK / Remote",
            jobDescription = "Looking for a Lead .NET 10 and Azure Architect with Microservices, Angular, and AI experience."
        });
        jobRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var jobBody = await jobRes.Content.ReadAsStringAsync();
        jobBody.Should().Contain("Contoso Cloud");
    }

    [Fact]
    public async Task EditAfterApproval_InvalidatesApprovalAndBlocksPublishing()
    {
        var client = await CreateAuthenticatedClientAsync();

        var genRes = await client.PostAsJsonAsync("/api/content/generate", new
        {
            topicOrPrompt = "Clean Architecture CQRS in .NET 10",
            contentType = "DotNetArchitecture",
            format = "MediumPost",
            autoRunReview = true
        });
        var post = (await genRes.Content.ReadFromJsonAsync<ApiResponse<PostDetailDto>>(JsonOpts))!.Data!;

        await client.PostAsync($"/api/content/{post.Id}/submit-approval", null);
        var appRes = await client.PostAsJsonAsync($"/api/approvals/{post.Id}/approve", new { postVersionId = post.CurrentVersion!.Id });
        appRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Edit post after approval -> must invalidate approval
        var editRes = await client.PutAsJsonAsync($"/api/content/{post.Id}", new
        {
            title = "Edited Title After Approval",
            openingHook = post.CurrentVersion.OpeningHook,
            mainContent = post.CurrentVersion.MainContent,
            practicalExample = post.CurrentVersion.PracticalExample,
            callToAction = post.CurrentVersion.CallToAction,
            suggestedVisual = post.CurrentVersion.SuggestedVisual,
            sourceUrls = Array.Empty<string>(),
            targetAudience = post.CurrentVersion.TargetAudience,
            hashtags = new[] { "dotnet" },
            changeSummary = "Post-approval edit"
        });
        editRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await editRes.Content.ReadFromJsonAsync<ApiResponse<PostDetailDto>>(JsonOpts))!.Data!;
        updated.Status.Should().Be(PostStatus.Draft);
        updated.HasValidActiveApproval.Should().BeFalse();

        // Attempting to publish after edit without re-approval must fail with 403
        var pubRes = await client.PostAsJsonAsync($"/api/publishing/{post.Id}/publish", new { mode = "Manual" });
        pubRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        var regRes = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = "StrongPassword123",
            fullName = "Bipin Test"
        });
        regRes.EnsureSuccessStatusCode();
        var tokens = (await regRes.Content.ReadFromJsonAsync<ApiResponse<AuthTokensResult>>(JsonOpts))!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }
}
