namespace ComplaintManagementSystem.Frontend.Models.Common;

public sealed record PagedResponseDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

