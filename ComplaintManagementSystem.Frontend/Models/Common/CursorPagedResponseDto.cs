namespace ComplaintManagementSystem.Frontend.Models.Common;

public sealed record CursorPagedResponseDto<T>(
    IReadOnlyList<T> Items,
    int PageSize,
    string? NextCursor,
    bool HasMore);

