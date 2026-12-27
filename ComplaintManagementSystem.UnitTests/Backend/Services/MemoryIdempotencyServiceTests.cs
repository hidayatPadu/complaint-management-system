using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class MemoryIdempotencyServiceTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("valid-key-123")]
    [InlineData("abc_XYZ:0123!~")]
    public void IsValidKey_ValidAscii_ReturnsTrue(string key)
    {
        using MemoryIdempotencyService service = new();
        Assert.True(service.IsValidKey(key));
    }

    [Fact]
    public void IsValidKey_MaxLength128_ValidAnd129Invalid()
    {
        using MemoryIdempotencyService service = new();
        Assert.True(service.IsValidKey(new string('k', 128)));
        Assert.False(service.IsValidKey(new string('k', 129)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("has\nnewline")]
    [InlineData("kunci\u00E9")]
    public void IsValidKey_InvalidChars_ReturnsFalse(string? key)
    {
        using MemoryIdempotencyService service = new();
        Assert.False(service.IsValidKey(key));
    }

    [Fact]
    public async Task ExecuteAsync_SameKeyAndFingerprint_ReplaysCachedResult()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();
        int invocations = 0;

        ServiceResult<string> first = await service.ExecuteAsync(
            ownerId, "key-replay", "fp-1", _ =>
            {
                Interlocked.Increment(ref invocations);
                return Task.FromResult(ServiceResult<string>.Success("ADN-1"));
            });

        ServiceResult<string> second = await service.ExecuteAsync(
            ownerId, "key-replay", "fp-1", _ =>
            {
                Interlocked.Increment(ref invocations);
                return Task.FromResult(ServiceResult<string>.Success("ADN-2"));
            });

        Assert.Equal(1, invocations);
        Assert.Equal("ADN-1", first.Value);
        Assert.Equal("ADN-1", second.Value);
    }

    [Fact]
    public async Task ExecuteAsync_DifferentOwnersSameKey_ExecuteIndependently()
    {
        using MemoryIdempotencyService service = new();
        Guid owner1 = Guid.NewGuid();
        Guid owner2 = Guid.NewGuid();

        ServiceResult<string> r1 = await service.ExecuteAsync(owner1, "shared-key", "fp-1", _ => Task.FromResult(ServiceResult<string>.Success("ONE")));
        ServiceResult<string> r2 = await service.ExecuteAsync(owner2, "shared-key", "fp-2", _ => Task.FromResult(ServiceResult<string>.Success("TWO")));

        Assert.Equal("ONE", r1.Value);
        Assert.Equal("TWO", r2.Value);
    }

    [Fact]
    public async Task ExecuteAsync_SameKeyDifferentFingerprint_ReturnsConflictWhenInFlightAndCached()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<ServiceResult<string>> ownerTask = service.ExecuteAsync(
            ownerId, "key-conflict", "fp-original", async ct =>
            {
                started.TrySetResult();
                await gate.Task.WaitAsync(ct);
                return ServiceResult<string>.Success("ADN-1");
            });

        await started.Task;

        ServiceResult<string> inFlightConflict = await service.ExecuteAsync(
            ownerId, "key-conflict", "fp-other", _ => Task.FromResult(ServiceResult<string>.Success("BAD")));
        Assert.Equal(ResultErrorType.Conflict, inFlightConflict.ErrorType);

        gate.TrySetResult();
        Assert.True((await ownerTask).IsSuccess);

        ServiceResult<string> cachedConflict = await service.ExecuteAsync(
            ownerId, "key-conflict", "fp-other", _ => Task.FromResult(ServiceResult<string>.Success("BAD")));
        Assert.Equal(ResultErrorType.Conflict, cachedConflict.ErrorType);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentIdenticalCalls_ExecuteOnceAndShareResult()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();
        int invocations = 0;

        Task<ServiceResult<string>>[] tasks = Enumerable.Range(0, 10)
            .Select(_ => service.ExecuteAsync(ownerId, "burst-key", "fp-same", async ct =>
            {
                Interlocked.Increment(ref invocations);
                await Task.Delay(30, ct);
                return ServiceResult<string>.Success("ADN-ONCE");
            }))
            .ToArray();

        ServiceResult<string>[] results = await Task.WhenAll(tasks);

        Assert.Equal(1, invocations);
        Assert.All(results, r =>
        {
            Assert.True(r.IsSuccess);
            Assert.Equal("ADN-ONCE", r.Value);
        });
    }

    [Fact]
    public async Task ExecuteAsync_WaiterCancellation_DoesNotCancelOwner()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<ServiceResult<string>> ownerTask = service.ExecuteAsync(
            ownerId, "key-concurrent", "fp-same", async ct =>
            {
                started.TrySetResult();
                await gate.Task.WaitAsync(ct);
                return ServiceResult<string>.Success("ADN-OK");
            });

        await started.Task;

        using CancellationTokenSource waiterCts = new();
        Task<ServiceResult<string>> waiterTask = service.ExecuteAsync(
            ownerId, "key-concurrent", "fp-same",
            _ => Task.FromResult(ServiceResult<string>.Success("SHOULD-NOT-RUN")),
            waiterCts.Token);

        waiterCts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiterTask);

        gate.TrySetResult();
        ServiceResult<string> ownerResult = await ownerTask;
        Assert.True(ownerResult.IsSuccess);
        Assert.Equal("ADN-OK", ownerResult.Value);
    }

    [Fact]
    public async Task ExecuteAsync_ValidationErrorAndException_AreNotCachedAndCleanUpInFlight()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();

        ServiceResult<string> failed = await service.ExecuteAsync(
            ownerId, "key-retryable", "fp-1", _ => Task.FromResult(ServiceResult<string>.Validation("ralat")));
        Assert.False(failed.IsSuccess);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteAsync<string>(ownerId, "key-retryable", "fp-1", _ => throw new InvalidOperationException("boom")));

        ServiceResult<string> retried = await service.ExecuteAsync(
            ownerId, "key-retryable", "fp-1", _ => Task.FromResult(ServiceResult<string>.Success("BERJAYA")));

        Assert.True(retried.IsSuccess);
        Assert.Equal("BERJAYA", retried.Value);
    }
}
