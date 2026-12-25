using ComplaintManagementSystem.Frontend.Domain;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Domain;

public sealed class AduanStatusHelperTests
{
    [Fact]
    public void GetAllowedNextStatuses_MirrorsBackendStateMachine()
    {
        Assert.Equal([AduanStatusHelper.DalamProses, AduanStatusHelper.Ditolak], AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.Baru));
        Assert.Equal([AduanStatusHelper.Selesai, AduanStatusHelper.Ditolak], AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.DalamProses));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.Selesai));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses(AduanStatusHelper.Ditolak));
        Assert.Empty(AduanStatusHelper.GetAllowedNextStatuses("Unknown"));
    }

    [Fact]
    public void RequiresCatatanAdmin_OnlyTrueForDitolak()
    {
        Assert.True(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.Ditolak));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.Baru));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.DalamProses));
        Assert.False(AduanStatusHelper.RequiresCatatanAdmin(AduanStatusHelper.Selesai));
    }

    [Fact]
    public void IsTerminal_MatchesSelesaiAndDitolak()
    {
        Assert.True(AduanStatusHelper.IsTerminal(AduanStatusHelper.Selesai));
        Assert.True(AduanStatusHelper.IsTerminal(AduanStatusHelper.Ditolak));
        Assert.False(AduanStatusHelper.IsTerminal(AduanStatusHelper.Baru));
        Assert.False(AduanStatusHelper.IsTerminal(AduanStatusHelper.DalamProses));
    }

    [Fact]
    public void GetDisplayLabelAndBadgeCssClass_ReturnExpectedValues()
    {
        Assert.Equal("Dalam Proses", AduanStatusHelper.GetDisplayLabel(AduanStatusHelper.DalamProses));
        Assert.Equal("cms-badge cms-badge-selesai", AduanStatusHelper.GetBadgeCssClass(AduanStatusHelper.Selesai));
        Assert.Equal("Tidak Diketahui", AduanStatusHelper.GetDisplayLabel(""));
    }
}

