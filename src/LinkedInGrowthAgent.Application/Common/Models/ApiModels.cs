namespace LinkedInGrowthAgent.Application.Common.Models;

public class ApiResponse<T>
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public T? Data { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
    public string? CorrelationId { get; init; }

    public static ApiResponse<T> Ok(T data, string message = "Success", string? correlationId = null) =>
        new() { Success = true, Data = data, Message = message, CorrelationId = correlationId };

    public static ApiResponse<T> Fail(string message, IReadOnlyList<string>? errors = null, string? correlationId = null) =>
        new() { Success = false, Message = message, Errors = errors ?? Array.Empty<string>(), CorrelationId = correlationId };
}

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
}

public class AppException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public IReadOnlyList<string> Details { get; }

    public AppException(string message, int statusCode = 400, string errorCode = "APP_ERROR", IReadOnlyList<string>? details = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Details = details ?? Array.Empty<string>();
    }
}
