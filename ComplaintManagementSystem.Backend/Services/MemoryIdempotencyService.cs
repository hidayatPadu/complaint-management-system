using System.Collections.Concurrent;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.Extensions.Caching.Memory;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class MemoryIdempotencyService : IIdempotencyService
{
    private const int MaxKeyLength = 128;
    private static readonly TimeSpan ResultTtl = TimeSpan.FromMinutes(5);

    private readonly IMemoryCache _memoryCache;
    private readonly ConcurrentDictionary<string, object> _inFlightOperations = new(StringComparer.Ordinal);

    public MemoryIdempotencyService(IMemoryCache memoryCache)
    {
        _memoryCache = memoryCache;
    }

    public bool IsValidKey(string? idempotencyKey)
    {
        if (string.IsNullOrEmpty(idempotencyKey) || idempotencyKey.Length > MaxKeyLength)
        {
            return false;
        }

        foreach (char character in idempotencyKey)
        {
            if (character is < '!' or > '~')
            {
                return false;
            }
        }

        return true;
    }

    public async Task<ServiceResult<T>> ExecuteAsync<T>(
        Guid ownerId,
        string idempotencyKey,
        Func<Task<ServiceResult<T>>> operation)
        where T : class
    {
        string cacheKey = $"idempotency:aduan:{ownerId:N}:{idempotencyKey}";

        if (_memoryCache.TryGetValue(cacheKey, out T? cachedValue) && cachedValue is not null)
        {
            return ServiceResult<T>.Success(cachedValue);
        }

        bool isOwner = false;
        Lazy<Task<ServiceResult<T>>> lazyTask = (Lazy<Task<ServiceResult<T>>>)_inFlightOperations.GetOrAdd(
            cacheKey,
            _ =>
            {
                isOwner = true;
                return new Lazy<Task<ServiceResult<T>>>(() => ExecuteAndCacheAsync(cacheKey, operation));
            });

        try
        {
            return await lazyTask.Value;
        }
        finally
        {
            if (isOwner)
            {
                _inFlightOperations.TryRemove(new KeyValuePair<string, object>(cacheKey, lazyTask));
            }
        }
    }

    private async Task<ServiceResult<T>> ExecuteAndCacheAsync<T>(
        string cacheKey,
        Func<Task<ServiceResult<T>>> operation)
        where T : class
    {
        // Semak semula cache selepas menjadi pemilik bagi mengelak race condition kecil.
        if (_memoryCache.TryGetValue(cacheKey, out T? cachedValue) && cachedValue is not null)
        {
            return ServiceResult<T>.Success(cachedValue);
        }

        ServiceResult<T> result = await operation();

        // Simpan hanya keputusan berjaya supaya ralat validasi sementara tidak mengunci kunci pengguna.
        if (result.IsSuccess && result.Value is not null)
        {
            MemoryCacheEntryOptions entryOptions = new()
            {
                AbsoluteExpirationRelativeToNow = ResultTtl,
                Size = 1
            };

            _memoryCache.Set(cacheKey, result.Value, entryOptions);
        }

        return result;
    }
}

