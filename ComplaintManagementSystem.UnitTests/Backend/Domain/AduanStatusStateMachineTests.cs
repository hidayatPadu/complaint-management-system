using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Backend.Domain;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Domain;

public sealed class AduanStatusStateMachineTests
{
    [Theory]
    [InlineData(StatusAduan.Baru, StatusAduan.DalamProses)]
    [InlineData(StatusAduan.Baru, StatusAduan.Ditolak)]
    [InlineData(StatusAduan.DalamProses, StatusAduan.Selesai)]
    [InlineData(StatusAduan.DalamProses, StatusAduan.Ditolak)]
    public void ValidateTransition_AllowedTransitions_ReturnNull(
        StatusAduan currentStatus,
        StatusAduan targetStatus)
    {
        Assert.Null(AduanStatusStateMachine.ValidateTransition(currentStatus, targetStatus));
    }

    [Theory]
    [InlineData(StatusAduan.Baru, StatusAduan.Baru)]
    [InlineData(StatusAduan.Baru, StatusAduan.Selesai)]
    [InlineData(StatusAduan.DalamProses, StatusAduan.Baru)]
    [InlineData(StatusAduan.DalamProses, StatusAduan.DalamProses)]
    [InlineData(StatusAduan.Selesai, StatusAduan.Baru)]
    [InlineData(StatusAduan.Selesai, StatusAduan.DalamProses)]
    [InlineData(StatusAduan.Selesai, StatusAduan.Selesai)]
    [InlineData(StatusAduan.Selesai, StatusAduan.Ditolak)]
    [InlineData(StatusAduan.Ditolak, StatusAduan.Baru)]
    [InlineData(StatusAduan.Ditolak, StatusAduan.DalamProses)]
    [InlineData(StatusAduan.Ditolak, StatusAduan.Selesai)]
    [InlineData(StatusAduan.Ditolak, StatusAduan.Ditolak)]
    [InlineData((StatusAduan)99, StatusAduan.DalamProses)]
    [InlineData(StatusAduan.Baru, (StatusAduan)99)]
    public void ValidateTransition_InvalidTerminalOrUnknownTransitions_ReturnError(
        StatusAduan currentStatus,
        StatusAduan targetStatus)
    {
        string? error = AduanStatusStateMachine.ValidateTransition(currentStatus, targetStatus);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData(StatusAduan.Ditolak, true)]
    [InlineData(StatusAduan.Baru, false)]
    [InlineData(StatusAduan.DalamProses, false)]
    [InlineData(StatusAduan.Selesai, false)]
    [InlineData((StatusAduan)99, false)]
    public void RequiresCatatanAdmin_OnlyTrueForDitolak(StatusAduan status, bool expected)
    {
        Assert.Equal(expected, AduanStatusStateMachine.RequiresCatatanAdmin(status));
    }
}
