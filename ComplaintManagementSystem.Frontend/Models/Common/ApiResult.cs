using System.Net;

namespace ComplaintManagementSystem.Frontend.Models.Common;

public sealed class ApiResult<T>
{
    public bool IsSuccess { get; private init; }
    public HttpStatusCode StatusCode { get; private init; }
    public T? Value { get; private init; }
    public string? ErrorMessage { get; private init; }
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; private init; } =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
    public int? RetryAfterSeconds { get; private init; }

    public bool IsUnauthorized => StatusCode == HttpStatusCode.Unauthorized;
    public bool IsForbidden => StatusCode == HttpStatusCode.Forbidden;
    public bool IsNotFound => StatusCode == HttpStatusCode.NotFound;
    public bool IsConflict => StatusCode == HttpStatusCode.Conflict;
    public bool IsRateLimited => StatusCode == HttpStatusCode.TooManyRequests;
    public bool IsServiceUnavailable => StatusCode == HttpStatusCode.ServiceUnavailable;

    public static ApiResult<T> Success(T value, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new ApiResult<T>
        {
            IsSuccess = true,
            StatusCode = statusCode,
            Value = value
        };
    }

    public static ApiResult<T> Failure(
        HttpStatusCode statusCode,
        string errorMessage,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null,
        int? retryAfterSeconds = null)
    {
        return new ApiResult<T>
        {
            IsSuccess = false,
            StatusCode = statusCode,
            ErrorMessage = errorMessage,
            FieldErrors = fieldErrors ?? new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase),
            RetryAfterSeconds = retryAfterSeconds
        };
    }

    public static ApiResult<T> NetworkError(string errorMessage)
    {
        return Failure(0, errorMessage);
    }
}

