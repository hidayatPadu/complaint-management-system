using System.ComponentModel.DataAnnotations;
using System.Net;

namespace ComplaintManagementSystem.Backend.Configuration;

public sealed class ReverseProxyOptions : IValidatableObject
{
    public const string SectionName = "ReverseProxy";

    // Lalai false supaya header X-Forwarded-For tidak dipercayai secara terbuka tanpa proksi rasmi.
    public bool Enabled { get; init; }

    [Range(1, 10, ErrorMessage = "ReverseProxy:ForwardLimit mesti antara 1 hingga 10")]
    public int ForwardLimit { get; init; } = 1;

    public string[] KnownProxies { get; init; } = [];

    public string[] KnownNetworks { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Enabled && KnownProxies.Length == 0 && KnownNetworks.Length == 0)
        {
            yield return new ValidationResult(
                "ReverseProxy:KnownProxies atau ReverseProxy:KnownNetworks wajib diisi apabila ReverseProxy:Enabled = true.",
                [nameof(KnownProxies), nameof(KnownNetworks)]);
        }

        foreach (string proxyIp in KnownProxies)
        {
            if (!IPAddress.TryParse(proxyIp, out _))
            {
                yield return new ValidationResult(
                    $"ReverseProxy:KnownProxies mengandungi alamat IP tidak sah: '{proxyIp}'.",
                    [nameof(KnownProxies)]);
            }
        }

        foreach (string networkCidr in KnownNetworks)
        {
            if (!System.Net.IPNetwork.TryParse(networkCidr, out _))
            {
                yield return new ValidationResult(
                    $"ReverseProxy:KnownNetworks mengandungi CIDR tidak sah: '{networkCidr}'.",
                    [nameof(KnownNetworks)]);
            }
        }
    }
}
