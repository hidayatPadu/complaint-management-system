using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Models.Auth;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "NoMatrik atau Email wajib diisi")]
    [StringLength(256, ErrorMessage = "NoMatrik atau Email tidak boleh melebihi 256 aksara")]
    public string? Identifier { get; init; }

    [Required(ErrorMessage = "Kata laluan wajib diisi")]
    [StringLength(128, ErrorMessage = "Kata laluan tidak boleh melebihi 128 aksara")]
    public string? Password { get; init; }
}

