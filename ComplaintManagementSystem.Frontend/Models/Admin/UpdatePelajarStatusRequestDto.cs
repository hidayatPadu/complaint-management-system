namespace ComplaintManagementSystem.Frontend.Models.Admin;

public sealed record UpdatePelajarStatusRequestDto(
    bool IsActive,
    string RowVersion);

