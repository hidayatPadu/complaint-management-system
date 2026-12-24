namespace ComplaintManagementSystem.Backend.Models.Common;

public sealed record RateLimitErrorResponse(
    string Title,
    string Detail,
    int Status,
    int RetryAfterSeconds);

