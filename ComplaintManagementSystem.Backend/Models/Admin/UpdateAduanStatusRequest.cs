using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Models.Admin;

public sealed class UpdateAduanStatusRequest
{
    [Required(ErrorMessage = "Status aduan wajib diisi")]
    [StringLength(32, ErrorMessage = "Status aduan tidak sah")]
    public string? Status { get; init; }

    [StringLength(1000, ErrorMessage = "Catatan admin tidak boleh melebihi 1000 aksara")]
    public string? CatatanAdmin { get; init; }

    [Required(ErrorMessage = "RowVersion wajib diisi")]
    [StringLength(32, ErrorMessage = "Format RowVersion tidak sah")]
    public string? RowVersion { get; init; }
}

