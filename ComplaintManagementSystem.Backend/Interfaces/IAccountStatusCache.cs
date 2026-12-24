using ComplaintManagementSystem.Backend.Data;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IAccountStatusCache
{
    Task<bool> IsPelajarActiveAsync(
        AppDbContext dbContext,
        Guid pelajarId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAdminActiveAsync(
        AppDbContext dbContext,
        Guid adminId,
        CancellationToken cancellationToken = default);

    void InvalidatePelajar(Guid pelajarId);

    void InvalidateAdmin(Guid adminId);
}

