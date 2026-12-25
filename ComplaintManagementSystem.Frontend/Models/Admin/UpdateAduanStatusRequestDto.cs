namespace ComplaintManagementSystem.Frontend.Models.Admin;

public sealed record UpdateAduanStatusRequestDto(
    string Status,
    string? CatatanAdmin,
    string RowVersion);

