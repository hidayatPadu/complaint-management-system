using ComplaintManagementSystem.Models;

namespace ComplaintManagementSystem.Interfaces;

public interface IFileStorageService
{
    Task<ImageSaveResult> SaveImageAsync(
        Stream fileStream,
        long fileLength,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}

