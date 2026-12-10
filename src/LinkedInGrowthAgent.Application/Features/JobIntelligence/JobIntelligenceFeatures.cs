using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LinkedInGrowthAgent.Application.Common.Interfaces;
using LinkedInGrowthAgent.Application.Common.Models;
using LinkedInGrowthAgent.Domain.Entities;
using LinkedInGrowthAgent.Domain.Enums;

namespace LinkedInGrowthAgent.Application.Features.JobIntelligence;

public record JobOpportunityDto(
    Guid Id,
    string JobTitle,
    string CompanyName,
    string? JobUrl,
    string Location,
    string JobDescription,
    decimal MatchScore,
    IReadOnlyList<string> MatchedSkills,
    IReadOnlyList<string> MissingSkills,
    IReadOnlyList<string> SuggestedPostTopics,
    string? RecruiterOutreachDraft,
    JobOpportunityStatus Status,
    string? Notes,
    DateTime CreatedAtUtc);

public record CreateAndAnalyzeJobCommand(
    string JobTitle,
    string CompanyName,
    string? JobUrl,
    string Location,
    string JobDescription,
    string? Notes) : IRequest<JobOpportunityDto>;

public record UpdateJobStatusCommand(Guid JobId, JobOpportunityStatus Status, string? Notes) : IRequest<JobOpportunityDto>;
public record GenerateOutreachDraftCommand(Guid JobId, string? RecruiterName = null) : IRequest<JobOpportunityDto>;
public record GetJobOpportunitiesQuery : IRequest<IReadOnlyList<JobOpportunityDto>>;

public class CreateJobValidator : AbstractValidator<CreateAndAnalyzeJobCommand>
{
    public CreateJobValidator()
    {
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.JobDescription).NotEmpty().MaximumLength(15000);
    }
}

internal sealed class JobAnalysisAIResponse
{
    public decimal MatchScore { get; set; }
    public List<string> MatchedSkills { get; set; } = new();
    public List<string> MissingSkills { get; set; } = new();
    public List<string> SuggestedPostTopics { get; set; } = new();
    public string RecruiterOutreachDraft { get; set; } = string.Empty;
}

public class JobIntelligenceHandlers :
    IRequestHandler<CreateAndAnalyzeJobCommand, JobOpportunityDto>,
    IRequestHandler<UpdateJobStatusCommand, JobOpportunityDto>,
    IRequestHandler<GenerateOutreachDraftCommand, JobOpportunityDto>,
    IRequestHandler<GetJobOpportunitiesQuery, IReadOnlyList<JobOpportunityDto>>
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAIClient _aiClient;
    private readonly IPromptInjectionGuard _guard;

    public JobIntelligenceHandlers(IApplicationDbContext db, ICurrentUserService currentUser, IAIClient aiClient, IPromptInjectionGuard guard)
    {
        _db = db;
        _currentUser = currentUser;
        _aiClient = aiClient;
        _guard = guard;
    }

    public async Task<JobOpportunityDto> Handle(CreateAndAnalyzeJobCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var profile = await _db.ProfessionalProfiles
            .Include(p => p.ProfileSkills).ThenInclude(ps => ps.Skill)
            .FirstOrDefaultAsync(p => p.UserId == userId && !p.IsDeleted, cancellationToken);

        var userSkills = profile?.ProfileSkills.Select(s => s.Skill.Name).ToList()
            ?? new List<string> { "C#", ".NET 10", "ASP.NET Core", "Angular", "Azure", "Microservices" };

        var safeJd = _guard.SanitizeUntrustedInput(request.JobDescription, 6000);
        var prompt = $@"Compare this candidate's verified skills against the job description. Never fabricate candidate experience or skills they don't have.
Candidate Profile: {profile?.FullName ?? "Technical Lead"}, {profile?.YearsOfExperience ?? 9} yrs exp, {profile?.CurrentDesignation ?? "Senior Full Stack .NET Developer"}
Candidate Skills: {string.Join(", ", userSkills)}

Target Role: {request.JobTitle} at {request.CompanyName} ({request.Location})
Job Description:
{safeJd}

Return STRICT JSON:
{{
  ""matchScore"": 84,
  ""matchedSkills"": [""C#"", "".NET 10""],
  ""missingSkills"": [""...""],
  ""suggestedPostTopics"": [""...""],
  ""recruiterOutreachDraft"": ""A polite, concise, non-automated draft message for the user to manually review and send.""
}}";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<JobAnalysisAIResponse>(
            "JobIntelligenceAnalysis",
            "You are a career intelligence advisor for a Senior .NET & AI Architect. Never invent candidate credentials. Return strict JSON.",
            prompt, 0.3, 1400, cancellationToken);

        var job = new JobOpportunity
        {
            UserId = userId,
            JobTitle = request.JobTitle.Trim(),
            CompanyName = request.CompanyName.Trim(),
            JobUrl = request.JobUrl?.Trim(),
            Location = request.Location.Trim(),
            JobDescription = safeJd,
            MatchScore = Math.Clamp(aiResult.Data.MatchScore, 0, 100),
            MatchedSkillsJson = JsonSerializer.Serialize(aiResult.Data.MatchedSkills),
            MissingSkillsJson = JsonSerializer.Serialize(aiResult.Data.MissingSkills),
            SuggestedPostTopicsJson = JsonSerializer.Serialize(aiResult.Data.SuggestedPostTopics),
            RecruiterOutreachDraft = aiResult.Data.RecruiterOutreachDraft,
            Status = JobOpportunityStatus.Saved,
            Notes = request.Notes?.Trim()
        };

        _db.JobOpportunities.Add(job);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(job);
    }

    public async Task<JobOpportunityDto> Handle(UpdateJobStatusCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var job = await _db.JobOpportunities.FirstOrDefaultAsync(j => j.Id == request.JobId && j.UserId == userId && !j.IsDeleted, cancellationToken)
            ?? throw new AppException("Job opportunity not found.", 404, "NOT_FOUND");

        job.Status = request.Status;
        if (request.Notes is not null) job.Notes = request.Notes.Trim();
        job.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return Map(job);
    }

    public async Task<JobOpportunityDto> Handle(GenerateOutreachDraftCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var job = await _db.JobOpportunities.FirstOrDefaultAsync(j => j.Id == request.JobId && j.UserId == userId && !j.IsDeleted, cancellationToken)
            ?? throw new AppException("Job opportunity not found.", 404, "NOT_FOUND");

        var profile = await _db.ProfessionalProfiles.FirstOrDefaultAsync(p => p.UserId == userId && !p.IsDeleted, cancellationToken);
        var prompt = $@"Write a concise, genuine LinkedIn recruiter outreach draft (for the user to copy and send manually; never auto-sent).
Candidate: {profile?.FullName ?? "Bipin"}, {profile?.CurrentDesignation ?? "Senior Full Stack .NET Developer / Technical Lead"} ({profile?.YearsOfExperience ?? 9} yrs)
Recruiter Name: {request.RecruiterName ?? "Hiring Team"}
Role: {job.JobTitle} at {job.CompanyName}
Matched Skills: {job.MatchedSkillsJson}
Return JSON {{ ""recruiterOutreachDraft"": ""..."" }}";

        var aiResult = await _aiClient.GenerateStructuredJsonAsync<JobAnalysisAIResponse>(
            "RecruiterOutreachDraft",
            "Write natural, humble, high-signal professional outreach drafts without exaggeration.",
            prompt, 0.4, 700, cancellationToken);

        job.RecruiterOutreachDraft = aiResult.Data.RecruiterOutreachDraft;
        job.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return Map(job);
    }

    public async Task<IReadOnlyList<JobOpportunityDto>> Handle(GetJobOpportunitiesQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new AppException("Unauthorized.", 401, "UNAUTHORIZED");
        var list = await _db.JobOpportunities
            .Where(j => j.UserId == userId && !j.IsDeleted)
            .OrderByDescending(j => j.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(Map).ToList();
    }

    private static JobOpportunityDto Map(JobOpportunity j) => new(
        j.Id, j.JobTitle, j.CompanyName, j.JobUrl, j.Location, j.JobDescription,
        j.MatchScore,
        JsonSerializer.Deserialize<List<string>>(j.MatchedSkillsJson) ?? new List<string>(),
        JsonSerializer.Deserialize<List<string>>(j.MissingSkillsJson) ?? new List<string>(),
        JsonSerializer.Deserialize<List<string>>(j.SuggestedPostTopicsJson) ?? new List<string>(),
        j.RecruiterOutreachDraft, j.Status, j.Notes, j.CreatedAtUtc);
}
