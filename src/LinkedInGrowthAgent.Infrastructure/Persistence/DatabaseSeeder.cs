using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Infrastructure.Identity;
using LinkedInGrowthAgent.Infrastructure.Options;

namespace LinkedInGrowthAgent.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var seedOptions = scope.ServiceProvider.GetRequiredService<IOptions<SeedAdminOptions>>().Value;

        if (db.Database.IsSqlServer())
        {
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(ct);
        }

        foreach (var roleName in new[] { "Admin", "Creator" })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
        }

        var adminEmail = string.IsNullOrWhiteSpace(seedOptions.Email) ? "admin@linkedingrowthagent.local" : seedOptions.Email;
        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser is null)
        {
            adminUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = adminEmail,
                Email = adminEmail,
                FullName = string.IsNullOrWhiteSpace(seedOptions.FullName) ? "Bipin Kumar" : seedOptions.FullName,
                EmailConfirmed = true,
                IsActive = true
            };

            var createResult = await userManager.CreateAsync(adminUser,
                string.IsNullOrWhiteSpace(seedOptions.Password) ? "ChangeMe!123456" : seedOptions.Password);

            if (createResult.Succeeded)
            {
                await userManager.AddToRolesAsync(adminUser, new[] { "Admin", "Creator" });
            }
        }

        await SeedUserDefaultsAsync(db, adminUser.Id, adminUser.FullName, ct);
        await SeedSystemPromptTemplatesAsync(db, ct);
    }

    public static async Task SeedUserDefaultsAsync(ApplicationDbContext db, Guid userId, string fullName, CancellationToken ct = default)
    {
        // Seed ProfessionalProfile if missing
        if (!await db.ProfessionalProfiles.IgnoreQueryFilters().AnyAsync(p => p.UserId == userId, ct))
        {
            var profile = new ProfessionalProfile
            {
                UserId = userId,
                FullName = fullName,
                ProfessionalHeadline = "Senior Full Stack .NET Developer / Technical Lead | AI + .NET Application Engineering",
                ProfessionalSummary = "9-10 years of experience architecting and delivering enterprise full-stack applications with C#, .NET 10, ASP.NET Core, Angular, React, Azure, Microservices, and Applied AI.",
                YearsOfExperience = 9,
                CurrentDesignation = "Senior Full Stack .NET Developer / Technical Lead",
                CurrentCompany = "",
                CareerGoals = "AI + .NET Application Engineering",
                TargetJobRolesJson = JsonSerializer.Serialize(new[]
                {
                    "Technical Lead",
                    "Lead Full Stack .NET Developer",
                    "Senior .NET Architect",
                    "AI Application Engineer",
                    "AI Solution Architect"
                }),
                TargetLocationsJson = JsonSerializer.Serialize(new[] { "India", "USA", "UK" }),
                ContentPreferences = "Natural professional English, practical technical explanations, real-world examples, easy-to-understand language. Avoid generic AI language, excessive emojis, exaggerated claims, or fake experiences.",
                PreferredWritingTone = "Natural, practical, human-like senior engineering peer",
                Timezone = "Asia/Kolkata"
            };

            db.ProfessionalProfiles.Add(profile);

            var initialSkills = new[]
            {
                ("C#", "Language"), (".NET 10", "Framework"), ("ASP.NET Core", "Framework"),
                ("Web API", "Backend"), ("Entity Framework Core", "Data"), ("Angular", "Frontend"),
                ("React.js", "Frontend"), ("TypeScript", "Language"), ("Microsoft Azure", "Cloud"),
                ("Microservices", "Architecture"), ("CQRS", "Architecture"), ("SQL Server", "Database"),
                ("MongoDB", "Database"), ("Redis", "Caching"), ("Azure Service Bus", "Messaging"),
                ("Docker", "DevOps"), ("Kubernetes", "DevOps"), ("System Design", "Architecture"),
                ("Design Patterns", "Architecture"), ("Clean Architecture", "Architecture")
            };

            var existingSkills = await db.Skills.ToListAsync(ct);
            foreach (var (name, cat) in initialSkills)
            {
                var norm = name.ToLowerInvariant();
                var skill = existingSkills.FirstOrDefault(s => s.NormalizedName == norm);
                if (skill is null)
                {
                    skill = new Skill { Name = name, NormalizedName = norm, Category = cat };
                    db.Skills.Add(skill);
                    existingSkills.Add(skill);
                }

                db.ProfileSkills.Add(new ProfileSkill
                {
                    ProfessionalProfile = profile,
                    Skill = skill,
                    ProficiencyLevel = "Expert",
                    YearsUsed = 6,
                    IsPrimary = true
                });
            }

            var audiences = new[]
            {
                "Senior Software Developers", ".NET Developers", "Angular and React Developers",
                "Azure Engineers", "Microservices Engineers", "Software Architects",
                "Technical Leads", "Engineering Managers", "IT Recruiters", "Technical Recruiters"
            };

            int order = 1;
            foreach (var aud in audiences)
            {
                db.TargetAudiences.Add(new TargetAudience
                {
                    ProfessionalProfile = profile,
                    Name = aud,
                    Description = $"Target professional audience #{order}",
                    PriorityOrder = order++,
                    IsActive = true
                });
            }
        }

        // Seed ContentPillars summing to 100%
        if (!await db.ContentPillars.AnyAsync(p => p.UserId == userId, ct))
        {
            var pillars = new[]
            {
                new ContentPillar { UserId = userId, Name = ".NET / C# / ASP.NET Core", Slug = "dotnet-csharp-aspnet", Description = "Modern .NET 10, C#, EF Core, Web API performance and clean patterns", TargetPercentage = 25m, ColorHex = "#512BD4", DisplayOrder = 1, IsActive = true },
                new ContentPillar { UserId = userId, Name = "Microservices / System Design", Slug = "microservices-system-design", Description = "Distributed architecture, CQRS, resilience, messaging, and trade-offs", TargetPercentage = 20m, ColorHex = "#0EA5E9", DisplayOrder = 2, IsActive = true },
                new ContentPillar { UserId = userId, Name = "Azure / Cloud", Slug = "azure-cloud", Description = "Azure App Service, Service Bus, Key Vault, SQL, Blob Storage, observability", TargetPercentage = 15m, ColorHex = "#0078D4", DisplayOrder = 3, IsActive = true },
                new ContentPillar { UserId = userId, Name = "AI + .NET / GenAI / RAG", Slug = "ai-dotnet-genai-rag", Description = "Azure OpenAI, structured outputs, RAG pipelines, and Semantic Kernel in .NET", TargetPercentage = 20m, ColorHex = "#10B981", DisplayOrder = 4, IsActive = true },
                new ContentPillar { UserId = userId, Name = "Interview Preparation / Career", Slug = "interview-career", Description = "Technical leadership, senior/.NET architect interview topics, career positioning", TargetPercentage = 10m, ColorHex = "#F59E0B", DisplayOrder = 5, IsActive = true },
                new ContentPillar { UserId = userId, Name = "Real-world Engineering Lessons", Slug = "engineering-lessons", Description = "Debugging lessons, technical debt trade-offs, pragmatic software delivery", TargetPercentage = 10m, ColorHex = "#EF4444", DisplayOrder = 6, IsActive = true }
            };
            db.ContentPillars.AddRange(pillars);
        }

        // Seed Default AppSettings
        if (!await db.AppSettings.AnyAsync(s => s.UserId == userId, ct))
        {
            db.AppSettings.AddRange(
                new AppSetting { UserId = userId, Key = "AIReviewThreshold", Value = "80", Category = "AI", IsSensitive = false },
                new AppSetting { UserId = userId, Key = "Timezone", Value = "Asia/Kolkata", Category = "General", IsSensitive = false },
                new AppSetting { UserId = userId, Key = "PreferredPublishMode", Value = "Manual", Category = "Publishing", IsSensitive = false },
                new AppSetting { UserId = userId, Key = "ThemeMode", Value = "dark", Category = "UI", IsSensitive = false }
            );
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedSystemPromptTemplatesAsync(ApplicationDbContext db, CancellationToken ct)
    {
        if (await db.PromptTemplates.AnyAsync(t => t.UserId == null, ct)) return;

        db.PromptTemplates.AddRange(
            new PromptTemplate
            {
                Key = "linkedin-post-generator",
                Name = "LinkedIn Technical Post Generator",
                Category = "ContentGeneration",
                SystemPrompt = "You are a personal technical branding assistant for a Senior Full Stack .NET Developer & Technical Lead. Write in natural, clear, human-like English. Provide practical explanations and concrete examples. Never invent achievements, metrics, or fake experiences. Avoid excessive emojis.",
                UserPromptTemplate = "Topic: {{topic}}\nType: {{contentType}}\nFormat: {{format}}\nAudience: {{audience}}",
                Temperature = 0.45,
                MaxTokens = 2200,
                IsActive = true
            },
            new PromptTemplate
            {
                Key = "ai-quality-reviewer",
                Name = "AI Content Quality & Factuality Reviewer",
                Category = "Review",
                SystemPrompt = "Evaluate technical accuracy (30), audience relevance (20), readability (15), originality (15), professional tone (10), and career alignment (10). Flag any unsupported claims for human verification.",
                UserPromptTemplate = "Review post version: {{title}}\n{{content}}",
                Temperature = 0.2,
                MaxTokens = 1400,
                IsActive = true
            },
            new PromptTemplate
            {
                Key = "research-summarizer",
                Name = "Technical Research Topic Summarizer",
                Category = "Research",
                SystemPrompt = "Summarize official .NET, Azure, and AI technical updates concisely and suggest realistic LinkedIn post angles without hype.",
                UserPromptTemplate = "Title: {{title}}\nSource: {{source}}\nSummary: {{summary}}",
                Temperature = 0.3,
                MaxTokens = 900,
                IsActive = true
            });

        await db.SaveChangesAsync(ct);
    }
}
