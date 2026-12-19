using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Models.Admin;

public sealed class CreatePelajarRequest
{
    [Required(ErrorMessage = "NoMatrik wajib diisi")]
    [StringLength(32, MinimumLength = 3, ErrorMessage = "NoMatrik mesti antara 3 hingga 32 aksara")]
    public string? NoMatrik { get; init; }

    [Required(ErrorMessage = "Email wajib diisi")]
    [EmailAddress(ErrorMessage = "Format email tidak sah")]
    [StringLength(256, ErrorMessage = "Email tidak boleh melebihi 256 aksara")]
    public string? Email { get; init; }

    [Required(ErrorMessage = "Nama wajib diisi")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Nama mesti antara 2 hingga 150 aksara")]
    public string? Nama { get; init; }

    [Required(ErrorMessage = "Tarikh lahir wajib diisi")]
    public DateOnly? DateOfBirth { get; init; }

    [Required(ErrorMessage = "Kata laluan sementara wajib diisi")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Kata laluan mesti antara 8 hingga 128 aksara")]
    public string? Password { get; init; }
}

