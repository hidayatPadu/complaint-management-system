using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Common;

namespace ComplaintManagementSystem.Interfaces;

public interface IFileStorageService
{
    Task<ServiceResult<StoredImage>> SaveImageAsync(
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
