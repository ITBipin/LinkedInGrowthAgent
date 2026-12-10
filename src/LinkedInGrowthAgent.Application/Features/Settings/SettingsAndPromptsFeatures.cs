using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Application.Features.Settings;

public record PromptTemplateDto(
    Guid Id,
    string Key,
    string Name,
    string Category,
    string SystemPrompt,
    string UserPromptTemplate,
    int Version,
    double Temperature,
    int MaxTokens,
    bool IsActive);

public record UpsertPromptTemplateCommand(
    Guid? Id,
    string Key,
    string Name,
    string Category,
    string SystemPrompt,
    string UserPromptTemplate,
    double Temperature,
    int MaxTokens,
    bool IsActive) : IRequest<PromptTemplateDto>;

public record SettingItemDto(string Key, string Value, string Category, bool IsSensitive);

public record SettingsOverviewDto(
    IReadOnlyList<SettingItemDto> Settings,
    bool AzureOpenAIConfigured,
    string ActiveDeploymentName,
    bool LinkedInConfigured);

public record UpdateSettingsCommand(IReadOnlyList<SettingItemDto> Settings) : IRequest<SettingsOverviewDto>;
public record GetSettingsQuery : IRequest<SettingsOverviewDto>;
public record GetPromptTemplatesQuery : IRequest<IReadOnlyList<PromptTemplateDto>>;
public record TestAzureOpenAIConnectionQuery : IRequest<(bool Connected, string Message, string DeploymentName)>;

public class SettingsHandlers :
    IRequestHandler<GetSettingsQuery, SettingsOverviewDto>,
    IRequestHandler<UpdateSettingsCommand, SettingsOverviewDto>,
    IRequestHandler<GetPromptTemplatesQuery, IReadOnlyList<PromptTemplateDto>>,
    IRequestHandler<UpsertPromptTemplateCommand, PromptTemplateDto>,
    IRequestHandler<TestAzureOpenAIConnectionQuery, (bool Connected, string Message, string DeploymentName)>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAIClient _aiClient;
    private readonly ILinkedInClient _linkedIn;
    private readonly IAuditService _audit;

    public SettingsHandlers(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IAIClient aiClient,
        ILinkedInClient linkedIn,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _aiClient = aiClient;
        _linkedIn = linkedIn;
        _audit = audit;
    }

    public async Task<SettingsOverviewDto> Handle(GetSettingsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var settings = await _db.AppSettings
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.Category).ThenBy(s => s.Key)
            .ToListAsync(cancellationToken);

        return new SettingsOverviewDto(
            settings.Select(s => new SettingItemDto(s.Key, s.IsSensitive ? "********" : s.Value, s.Category, s.IsSensitive)).ToList(),
            _aiClient.IsConfigured,
            _aiClient.ActiveDeploymentName,
            _linkedIn.IsConfigured);
    }

    public async Task<SettingsOverviewDto> Handle(UpdateSettingsCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var existing = await _db.AppSettings.Where(s => s.UserId == userId).ToListAsync(cancellationToken);

        foreach (var item in request.Settings.Where(s => !string.IsNullOrWhiteSpace(s.Key)))
        {
            if (item.IsSensitive && item.Value == "********") continue;
            var match = existing.FirstOrDefault(e => e.Key.Equals(item.Key, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                _db.AppSettings.Add(new AppSetting
                {
                    UserId = userId,
                    Key = item.Key.Trim(),
                    Value = item.Value.Trim(),
                    Category = string.IsNullOrWhiteSpace(item.Category) ? "General" : item.Category.Trim(),
                    IsSensitive = item.IsSensitive
                });
            }
            else
            {
                match.Value = item.Value.Trim();
                match.Category = string.IsNullOrWhiteSpace(item.Category) ? match.Category : item.Category.Trim();
                match.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _audit.LogAsync(userId, "AppSetting", userId.ToString(), "SettingsUpdated",
            new { Keys = request.Settings.Select(s => s.Key).ToArray() }, cancellationToken);

        return await Handle(new GetSettingsQuery(), cancellationToken);
    }

    public async Task<IReadOnlyList<PromptTemplateDto>> Handle(GetPromptTemplatesQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var list = await _db.PromptTemplates
            .Where(t => t.UserId == userId || t.UserId == null)
            .OrderBy(t => t.Category).ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        return list.Select(Map).ToList();
    }

    public async Task<PromptTemplateDto> Handle(UpsertPromptTemplateCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        PromptTemplate? entity = null;
        if (request.Id.HasValue)
            entity = await _db.PromptTemplates.FirstOrDefaultAsync(t => t.Id == request.Id.Value && (t.UserId == userId || t.UserId == null), cancellationToken);

        if (entity is null)
        {
            entity = new PromptTemplate
            {
                UserId = userId,
                Key = request.Key.Trim(),
                Name = request.Name.Trim(),
                Category = request.Category.Trim(),
                SystemPrompt = request.SystemPrompt,
                UserPromptTemplate = request.UserPromptTemplate,
                Temperature = request.Temperature,
                MaxTokens = request.MaxTokens,
                IsActive = request.IsActive,
                Version = 1
            };
            _db.PromptTemplates.Add(entity);
        }
        else
        {
            entity.Name = request.Name.Trim();
            entity.Category = request.Category.Trim();
            entity.SystemPrompt = request.SystemPrompt;
            entity.UserPromptTemplate = request.UserPromptTemplate;
            entity.Temperature = request.Temperature;
            entity.MaxTokens = request.MaxTokens;
            entity.IsActive = request.IsActive;
            entity.Version += 1;
            entity.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public Task<(bool Connected, string Message, string DeploymentName)> Handle(TestAzureOpenAIConnectionQuery request, CancellationToken cancellationToken) =>
        _aiClient.TestConnectionAsync(cancellationToken);

    private static PromptTemplateDto Map(PromptTemplate t) => new(
        t.Id, t.Key, t.Name, t.Category, t.SystemPrompt, t.UserPromptTemplate,
        t.Version, t.Temperature, t.MaxTokens, t.IsActive);
}
