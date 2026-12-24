using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IIdempotencyService
{
    bool IsValidKey(string? idempotencyKey);

    Task<ServiceResult<T>> ExecuteAsync<T>(
        Guid ownerId,
        string idempotencyKey,
        string requestFingerprint,
        Func<CancellationToken, Task<ServiceResult<T>>> operation,
        CancellationToken cancellationToken = default)
        where T : class;
}
