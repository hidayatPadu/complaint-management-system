namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface IImageBlobInterop
{
    Task<string> CreateObjectUrlAsync(byte[] bytes, string contentType);
    Task RevokeObjectUrlAsync(string? url);
}

