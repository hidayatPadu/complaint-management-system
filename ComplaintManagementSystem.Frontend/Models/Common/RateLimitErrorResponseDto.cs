namespace ComplaintManagementSystem.Frontend.Models.Common;

public sealed record RateLimitErrorResponseDto(
    string Title,
    string Detail,
    int Status,
    int RetryAfterSeconds);

