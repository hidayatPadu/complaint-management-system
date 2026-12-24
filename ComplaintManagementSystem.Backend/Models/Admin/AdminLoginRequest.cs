using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Models.Admin;

public sealed class AdminLoginRequest
{
    [Required(ErrorMessage = "Email admin wajib diisi")]
    [EmailAddress(ErrorMessage = "Format email admin tidak sah")]
    [StringLength(256, ErrorMessage = "Email admin tidak boleh melebihi 256 aksara")]
    public string? Email { get; init; }

    [Required(ErrorMessage = "Kata laluan wajib diisi")]
    [StringLength(128, ErrorMessage = "Kata laluan tidak boleh melebihi 128 aksara")]
    public string? Password { get; init; }
}

