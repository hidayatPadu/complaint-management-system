using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Configuration;

public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    // Lalai false supaya header X-Forwarded-For tidak dipercayai secara terbuka tanpa proksi rasmi.
    public bool Enabled { get; init; }

    [Range(1, 10, ErrorMessage = "ReverseProxy:ForwardLimit mesti antara 1 hingga 10")]
    public int ForwardLimit { get; init; } = 1;

    public string[] KnownProxies { get; init; } = [];

    public string[] KnownNetworks { get; init; } = [];
}

