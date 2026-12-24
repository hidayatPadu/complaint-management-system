using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IFileStorageService
{
    Task<ServiceResult<StoredImage>> SaveImageAsync(
        Stream fileStream,
        long fileLength,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Stream>> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}
