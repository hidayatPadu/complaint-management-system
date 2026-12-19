using System.Text.Json.Serialization;
using ComplaintManagementSystem.Models;

namespace ComplaintManagementSystem.Serialization;

[JsonSerializable(typeof(Pelajar))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(DatabaseHealthResponse))]
[JsonSerializable(typeof(AduanResponse))]
[JsonSerializable(typeof(PagedResponse<AduanResponse>))]
internal partial class AppJsonContext : JsonSerializerContext;

