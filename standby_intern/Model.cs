using System.ComponentModel.DataAnnotations;

namespace standby_intern.Models;

public class Pelajar
{
    [Required(ErrorMessage = "Id wajib diisi")]
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Nama wajib diisi")]
    public string? Nama { get; set; }

    [Required(ErrorMessage = "Tarikh lahir wajib diisi")]
    public DateTime? DateOfBirth { get; set; }
}

