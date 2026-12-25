using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class MemoryIdempotencyServiceTests
{
    [Theory]
    [InlineData("valid-key-123")]
    [InlineData("abc_XYZ:0123")]
    public void IsValidKey_ValidAscii_ReturnsTrue(string key)
    {
        using MemoryIdempotencyService service = new();
        Assert.True(service.IsValidKey(key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("has\nnewline")]
    public void IsValidKey_InvalidChars_ReturnsFalse(string? key)
    {
        using MemoryIdempotencyService service = new();
        Assert.False(service.IsValidKey(key));
    }

    [Fact]
    public void IsValidKey_Over128Chars_ReturnsFalse()
    {
        using MemoryIdempotencyService service = new();
        Assert.False(service.IsValidKey(new string('a', 129)));
    }

    [Fact]
    public async Task ExecuteAsync_SameKeyAndFingerprint_ReplaysCachedResult()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();
        int invocations = 0;

        ServiceResult<string> first = await service.ExecuteAsync(
            ownerId,
            "key-replay",
            "fp-1",
            _ =>
            {
                Interlocked.Increment(ref invocations);
                return Task.FromResult(ServiceResult<string>.Success("ADN-1"));
            });

        ServiceResult<string> second = await service.ExecuteAsync(
            ownerId,
            "key-replay",
            "fp-1",
            _ =>
            {
                Interlocked.Increment(ref invocations);
                return Task.FromResult(ServiceResult<string>.Success("ADN-2"));
            });

        Assert.Equal(1, invocations);
        Assert.Equal("ADN-1", first.Value);
        Assert.Equal("ADN-1", second.Value);
    }

    [Fact]
    public async Task ExecuteAsync_SameKeyDifferentFingerprint_ReturnsConflict()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();

        await service.ExecuteAsync(
            ownerId,
            "key-conflict",
            "fp-original",
            _ => Task.FromResult(ServiceResult<string>.Success("ADN-1")));

        ServiceResult<string> conflict = await service.ExecuteAsync(
            ownerId,
            "key-conflict",
            "fp-changed",
            _ => Task.FromResult(ServiceResult<string>.Success("ADN-2")));

        Assert.False(conflict.IsSuccess);
        Assert.Equal(ResultErrorType.Conflict, conflict.ErrorType);
    }

    [Fact]
    public async Task ExecuteAsync_WaiterCancellation_DoesNotCancelOwner()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<ServiceResult<string>> ownerTask = service.ExecuteAsync(
            ownerId,
            "key-concurrent",
            "fp-same",
            async ct =>
            {
                started.TrySetResult();
                await gate.Task.WaitAsync(ct);
                return ServiceResult<string>.Success("ADN-OK");
            });

        await started.Task;

        using CancellationTokenSource waiterCts = new();
        Task<ServiceResult<string>> waiterTask = service.ExecuteAsync(
            ownerId,
            "key-concurrent",
            "fp-same",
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
    public async Task ExecuteAsync_ValidationError_IsNotCached()
    {
        using MemoryIdempotencyService service = new();
        Guid ownerId = Guid.NewGuid();

        ServiceResult<string> failed = await service.ExecuteAsync(
            ownerId,
            "key-retryable",
            "fp-1",
            _ => Task.FromResult(ServiceResult<string>.Validation("ralat sementara")));

        ServiceResult<string> retried = await service.ExecuteAsync(
            ownerId,
            "key-retryable",
            "fp-1",
            _ => Task.FromResult(ServiceResult<string>.Success("BERJAYA")));

        Assert.False(failed.IsSuccess);
        Assert.True(retried.IsSuccess);
        Assert.Equal("BERJAYA", retried.Value);
    }
}

