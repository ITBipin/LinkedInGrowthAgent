namespace LinkedInGrowthAgent.Domain.Enums;

public enum PostStatus
{
    Draft = 0,
    AIReviewPending = 1,
    AIReviewed = 2,
    PendingApproval = 3,
    Approved = 4,
    Scheduled = 5,
    Publishing = 6,
    Published = 7,
    Rejected = 8,
    Failed = 9,
    OutcomeUnknown = 10
}

public enum ContentType
{
    EducationalTechnical = 0,
    CSharpCodingTip = 1,
    DotNetArchitecture = 2,
    MicroservicesConcept = 3,
    AzureTechnical = 4,
    SystemDesign = 5,
    InterviewPreparation = 6,
    AiDotNet = 7,
    RagImplementation = 8,
    EngineeringLesson = 9,
    CareerDevelopment = 10,
    TechnologyComparison = 11
}

public enum ContentFormat
{
    ShortPost = 0,
    MediumPost = 1,
    DetailedTechnicalPost = 2,
    QuestionBasedPost = 3,
    CarouselContent = 4,
    EducationalInfographic = 5
}

public enum ResearchTopicStatus
{
    Discovered = 0,
    IdeaGenerated = 1,
    Dismissed = 2,
    Archived = 3
}

public enum ContentIdeaStatus
{
    Pending = 0,
    DraftCreated = 1,
    Dismissed = 2
}

public enum MediaAssetType
{
    Diagram = 0,
    Infographic = 1,
    CarouselSlide = 2,
    Illustration = 3,
    UploadedImage = 4
}

public enum SourceVerificationStatus
{
    NotApplicable = 0,
    Verified = 1,
    PartiallyVerified = 2,
    Unverified = 3
}

public enum ApprovalAction
{
    Approved = 0,
    Rejected = 1,
    ModificationRequested = 2
}

public enum PublishMode
{
    LinkedInApi = 0,
    Manual = 1
}

public enum PublishingJobStatus
{
    Queued = 0,
    Processing = 1,
    Succeeded = 2,
    Failed = 3,
    OutcomeUnknown = 4,
    Cancelled = 5
}

public enum MetricSource
{
    LinkedInApi = 0,
    ManualCsvImport = 1,
    ManualEntry = 2
}

public enum JobOpportunityStatus
{
    Saved = 0,
    Applied = 1,
    Interviewing = 2,
    Offer = 3,
    Closed = 4
}
