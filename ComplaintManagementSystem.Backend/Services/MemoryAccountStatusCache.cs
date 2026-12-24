using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.Queries;
using ComplaintManagementSystem.Backend.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class MemoryAccountStatusCache : IAccountStatusCache
{
    private static readonly TimeSpan ActiveStatusTtl = TimeSpan.FromSeconds(20);
    private readonly IMemoryCache _memoryCache;

    public MemoryAccountStatusCache(IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
    }

    public async Task<bool> IsPelajarActiveAsync(
        AppDbContext dbContext,
        Guid pelajarId,
        CancellationToken cancellationToken = default)
    {
        string cacheKey = BuildStudentKey(pelajarId);
        if (_memoryCache.TryGetValue(cacheKey, out bool cachedIsActive))
        {
            return cachedIsActive;
        }

        bool isActive = await CompiledQueries.IsPelajarActiveAsync(dbContext, pelajarId, cancellationToken);
        SetEntry(cacheKey, isActive);
        return isActive;
    }

    public async Task<bool> IsAdminActiveAsync(
        AppDbContext dbContext,
        Guid adminId,
        CancellationToken cancellationToken = default)
    {
        string cacheKey = BuildAdminKey(adminId);
        if (_memoryCache.TryGetValue(cacheKey, out bool cachedIsActive))
        {
            return cachedIsActive;
        }

        bool isActive = await CompiledQueries.IsAdminActiveAsync(dbContext, adminId, cancellationToken);
        SetEntry(cacheKey, isActive);
        return isActive;
    }

    public void InvalidatePelajar(Guid pelajarId)
    {
        _memoryCache.Remove(BuildStudentKey(pelajarId));
    }

    public void InvalidateAdmin(Guid adminId)
    {
        _memoryCache.Remove(BuildAdminKey(adminId));
    }

    private void SetEntry(string cacheKey, bool isActive)
    {
        MemoryCacheEntryOptions entryOptions = new()
        {
            AbsoluteExpirationRelativeToNow = ActiveStatusTtl,
            Size = 1
        };

        _memoryCache.Set(cacheKey, isActive, entryOptions);
    }

    private static string BuildStudentKey(Guid pelajarId)
    {
        return $"student:active:{pelajarId:N}";
    }

    private static string BuildAdminKey(Guid adminId)
    {
        return $"admin:active:{adminId:N}";
    }
}

