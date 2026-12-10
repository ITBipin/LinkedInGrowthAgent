using System.Security.Cryptography;
using System.Text;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Infrastructure.AI;
using LinkedInGrowthAgent.Infrastructure.BackgroundJobs;
using LinkedInGrowthAgent.Infrastructure.Identity;
using LinkedInGrowthAgent.Infrastructure.LinkedIn;
using LinkedInGrowthAgent.Infrastructure.Options;
using LinkedInGrowthAgent.Infrastructure.Persistence;
using LinkedInGrowthAgent.Infrastructure.Research;
using LinkedInGrowthAgent.Infrastructure.Security;
using LinkedInGrowthAgent.Infrastructure.Storage;

namespace LinkedInGrowthAgent.Infrastructure;

public class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool configureHangfire = true,
        bool configureJwtAuth = true)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<EncryptionOptions>(configuration.GetSection(EncryptionOptions.SectionName));
        services.Configure<AzureOpenAIOptions>(configuration.GetSection(AzureOpenAIOptions.SectionName));
        services.Configure<LinkedInOptions>(configuration.GetSection(LinkedInOptions.SectionName));
        services.Configure<AzureBlobOptions>(configuration.GetSection(AzureBlobOptions.SectionName));
        services.Configure<SchedulerOptions>(configuration.GetSection(SchedulerOptions.SectionName));
        services.Configure<SeedAdminOptions>(configuration.GetSection(SeedAdminOptions.SectionName));

        var connStr = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=(localdb)\\mssqllocaldb;Database=LinkedInGrowthAgentDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connStr, sql => sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
        {
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = false;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.User.RequireUniqueEmail = true;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        if (configureJwtAuth)
        {
            var jwtOpts = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
            var rawSecret = string.IsNullOrWhiteSpace(jwtOpts.SecretKey)
                ? "DEV-ONLY-FALLBACK-SECRET-KEY-CHANGE-BEFORE-PRODUCTION-AT-LEAST-64-CHARS!"
                : jwtOpts.SecretKey;
            var keyBytes = Encoding.UTF8.GetBytes(rawSecret);
            if (keyBytes.Length < 32) keyBytes = SHA256.HashData(keyBytes);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOpts.Issuer,
                    ValidAudience = jwtOpts.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

            services.AddAuthorizationBuilder()
                .AddPolicy("RequireAuthenticatedUser", policy => policy.RequireAuthenticatedUser())
                .AddPolicy("RequireAdmin", policy => policy.RequireRole("Admin"));
        }

        if (configureHangfire)
        {
            services.AddHangfire(cfg => cfg
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(connStr, new SqlServerStorageOptions
                {
                    CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                    SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                    QueuePollInterval = TimeSpan.FromSeconds(15),
                    UseRecommendedIsolationLevel = true,
                    DisableGlobalLocks = true
                }));

            services.AddScoped<IJobScheduler, HangfireJobScheduler>();
        }

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IEncryptionService, AesEncryptionService>();
        services.AddSingleton<IPromptInjectionGuard, PromptInjectionGuard>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IAIClient, AzureOpenAIClientService>();
        services.AddScoped<IBlobStorageService, BlobStorageService>();
        services.AddScoped<IPublishingExecutor, PublishingExecutor>();
        services.AddScoped<RecurringAgentJobs>();

        services.AddHttpClient<IImageGenerator, ImageGeneratorService>(c => c.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient<IResearchFeedClient, ResearchFeedClient>(c => c.Timeout = TimeSpan.FromSeconds(12));
        services.AddHttpClient<ILinkedInClient, LinkedInClient>(c => c.Timeout = TimeSpan.FromSeconds(25));

        return services;
    }
}
