using System.Text.Json.Serialization;
using ComplaintManagementSystem.Models;

namespace ComplaintManagementSystem.Serialization;

[JsonSerializable(typeof(Pelajar))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(DatabaseHealthResponse))]
internal partial class AppJsonContext : JsonSerializerContext;

