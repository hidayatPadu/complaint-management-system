namespace ComplaintManagementSystem.Backend.Models.Common;

public sealed record CursorPagedResponse<T>(
    IReadOnlyList<T> Items,
    int PageSize,
    string? NextCursor,
    bool HasMore);

