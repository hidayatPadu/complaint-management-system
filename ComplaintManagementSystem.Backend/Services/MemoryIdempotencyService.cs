using System.Collections.Concurrent;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.Extensions.Caching.Memory;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class MemoryIdempotencyService : IIdempotencyService
{
    private const int MaxKeyLength = 128;
    private const string FingerprintMismatchMessage =
        "Idempotency-Key ini sudah digunakan untuk permintaan dengan kandungan berbeza.";

    private static readonly TimeSpan ResultTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);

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
        string requestFingerprint,
        Func<CancellationToken, Task<ServiceResult<T>>> operation,
        CancellationToken cancellationToken = default)
        where T : class
    {
        string cacheKey = $"idempotency:aduan:{ownerId:N}:{idempotencyKey}";

        if (_memoryCache.TryGetValue(cacheKey, out CachedEntry<T>? cached) && cached is not null)
        {
            return string.Equals(cached.RequestFingerprint, requestFingerprint, StringComparison.Ordinal)
                ? ServiceResult<T>.Success(cached.Value)
                : ServiceResult<T>.Conflict(FingerprintMismatchMessage);
        }

        InFlightEntry<T>? candidate = null;
        candidate = new InFlightEntry<T>(
            requestFingerprint,
            new Lazy<Task<ServiceResult<T>>>(
                () => ExecuteAndCacheAsync(cacheKey, requestFingerprint, candidate!, operation),
                LazyThreadSafetyMode.ExecutionAndPublication));

        InFlightEntry<T> existing = (InFlightEntry<T>)_inFlightOperations.GetOrAdd(cacheKey, candidate);
        bool isOwner = ReferenceEquals(existing, candidate);

        if (!isOwner)
        {
            if (!string.Equals(existing.RequestFingerprint, requestFingerprint, StringComparison.Ordinal))
            {
                return ServiceResult<T>.Conflict(FingerprintMismatchMessage);
            }

            // Pemanggil kedua hanya membatalkan penungguan sendiri tanpa meracuni operasi pemilik.
            return await existing.Execution.Value.WaitAsync(cancellationToken);
        }

        // Pemilik menunggu sehingga selesai supaya sumber scoped (AppDbContext & stream fail) kekal hidup.
        return await existing.Execution.Value;
    }

    private async Task<ServiceResult<T>> ExecuteAndCacheAsync<T>(
        string cacheKey,
        string requestFingerprint,
        InFlightEntry<T> inFlightEntry,
        Func<CancellationToken, Task<ServiceResult<T>>> operation)
        where T : class
    {
        try
        {
            if (_memoryCache.TryGetValue(cacheKey, out CachedEntry<T>? cached) && cached is not null)
            {
                return string.Equals(cached.RequestFingerprint, requestFingerprint, StringComparison.Ordinal)
                    ? ServiceResult<T>.Success(cached.Value)
                    : ServiceResult<T>.Conflict(FingerprintMismatchMessage);
            }

            // Pisahkan token pelaksanaan daripada RequestAborted klien supaya waiter serentak tidak terbatal.
            using CancellationTokenSource timeoutCts = new(OperationTimeout);
            ServiceResult<T> result = await operation(timeoutCts.Token);

            // Simpan hanya keputusan berjaya supaya ralat validasi sementara tidak mengunci kunci pengguna.
            if (result.IsSuccess && result.Value is not null)
            {
                MemoryCacheEntryOptions entryOptions = new()
                {
                    AbsoluteExpirationRelativeToNow = ResultTtl,
                    Size = 1
                };

                _memoryCache.Set(cacheKey, new CachedEntry<T>(requestFingerprint, result.Value), entryOptions);
            }

            return result;
        }
        finally
        {
            _inFlightOperations.TryRemove(new KeyValuePair<string, object>(cacheKey, inFlightEntry));
        }
    }

    private sealed record CachedEntry<T>(string RequestFingerprint, T Value)
        where T : class;

    private sealed record InFlightEntry<T>(
        string RequestFingerprint,
        Lazy<Task<ServiceResult<T>>> Execution)
        where T : class;
}
