using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Models.Admin;

public sealed class UpdatePelajarStatusRequest
{
    [Required(ErrorMessage = "Status IsActive wajib diisi")]
    public bool? IsActive { get; init; }
}

