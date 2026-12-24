using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Models.Admin;

public sealed class UpdatePelajarStatusRequest
{
    [Required(ErrorMessage = "Status IsActive wajib diisi")]
    public bool? IsActive { get; init; }

    [Required(ErrorMessage = "RowVersion wajib diisi")]
    [StringLength(32, ErrorMessage = "Format RowVersion tidak sah")]
    public string? RowVersion { get; init; }
}

