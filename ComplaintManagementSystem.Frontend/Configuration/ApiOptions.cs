namespace ComplaintManagementSystem.Frontend.Configuration;

public sealed class ApiOptions
{
    public const string SectionName = "Api";

    public string BaseUrl { get; init; } = string.Empty;

    public Uri ResolveBaseUri(string fallbackBaseAddress)
    {
        string candidate = string.IsNullOrWhiteSpace(BaseUrl) ? fallbackBaseAddress : BaseUrl.Trim();
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri))
        {
            throw new InvalidOperationException($"Api:BaseUrl tidak sah: '{candidate}'.");
        }

        return uri.AbsoluteUri.EndsWith('/')
            ? uri
            : new Uri(uri.AbsoluteUri + "/");
    }
}

