using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IIdempotencyService
{
    bool IsValidKey(string? idempotencyKey);

    Task<ServiceResult<T>> ExecuteAsync<T>(
        Guid ownerId,
        string idempotencyKey,
        Func<Task<ServiceResult<T>>> operation)
        where T : class;
}

