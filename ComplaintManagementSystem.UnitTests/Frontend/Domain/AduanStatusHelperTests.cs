using ComplaintManagementSystem.Frontend.Domain;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Domain;

public sealed class AduanStatusHelperTests
{
    [Fact]
    public void AllStatuses_ContainsFourStatusesInOrder()
    {
        Assert.Equal(
            [AduanStatusHelper.Baru, AduanStatusHelper.DalamProses, AduanStatusHelper.Selesai, AduanStatusHelper.Ditolak],
            AduanStatusHelper.AllStatuses);
    }

    [Fact]
    public void GetAllowedNextStatuses_MirrorsBackendStateMachine()
    {
        Assert.Equal([AduanStatusHelper.DalamProses, AduanStatusHelper.Ditolak], AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.Baru));
        Assert.Equal([AduanStatusHelper.Selesai, AduanStatusHelper.Ditolak], AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.DalamProses));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.Selesai));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.Ditolak));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses("Unknown"));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses(null));
    }

    [Fact]
    public void RequiresCatatanAdmin_OnlyTrueForDitolak()
    {
        Assert.True(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.Ditolak));
        Assert.True(AduanStatusHelper.RequiresCatatanAdmin("ditolak"));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.Baru));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.DalamProses));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.Selesai));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(null));
    }

    [Fact]
    public void IsTerminal_MatchesSelesaiAndDitolak()
    {
        Assert.True(AduanStatusHelper.IsTerminal(AduanStatusHelper.Selesai));
        Assert.True(AduanStatusHelper.IsTerminal(AduanStatusHelper.Ditolak));
        Assert.False(AduanStatusHelper.IsTerminal(AduanStatusHelper.Baru));
        Assert.False(AduanStatusHelper.IsTerminal(AduanStatusHelper.DalamProses));
        Assert.False(AduanStatusHelper.IsTerminal(null));
    }

    [Fact]
    public void GetDisplayLabelAndBadgeCssClass_ReturnExpectedValues()
    {
        Assert.Equal("Baru", AduanStatusHelper.GetDisplayLabel(AduanStatusHelper.Baru));
        Assert.Equal("Dalam Proses", AduanStatusHelper.GetDisplayLabel(AduanStatusHelper.DalamProses));
        Assert.Equal("Selesai", AduanStatusHelper.GetDisplayLabel(AduanStatusHelper.Selesai));
        Assert.Equal("Ditolak", AduanStatusHelper.GetDisplayLabel(AduanStatusHelper.Ditolak));
        Assert.Equal("Tidak Diketahui", AduanStatusHelper.GetDisplayLabel(""));
        Assert.Equal("Custom", AduanStatusHelper.GetDisplayLabel("Custom"));

        Assert.Equal("cms-badge cms-badge-baru", AduanStatusHelper.GetBadgeCssClass(AduanStatusHelper.Baru));
        Assert.Equal("cms-badge cms-badge-proses", AduanStatusHelper.GetBadgeCssClass(AduanStatusHelper.DalamProses));
        Assert.Equal("cms-badge cms-badge-selesai", AduanStatusHelper.GetBadgeCssClass(AduanStatusHelper.Selesai));
        Assert.Equal("cms-badge cms-badge-ditolak", AduanStatusHelper.GetBadgeCssClass(AduanStatusHelper.Ditolak));
        Assert.Equal("cms-badge cms-badge-neutral", AduanStatusHelper.GetBadgeCssClass("Other"));
    }
}
