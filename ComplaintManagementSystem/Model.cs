using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ComplaintManagementSystem.Models;

public class Pelajar
{
    [Required(ErrorMessage = "Id wajib diisi")]
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Nama wajib diisi")]
    public string? Nama { get; set; }

    [Required(ErrorMessage = "Tarikh lahir wajib diisi")]
    public DateTime? DateOfBirth { get; set; }
}



public sealed record TokenResponse(string Token);

public sealed record DatabaseHealthResponse(string Status, string Database);

[JsonSerializable(typeof(Pelajar))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(DatabaseHealthResponse))]
internal partial class AppJsonContext : JsonSerializerContext;

