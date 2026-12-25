namespace ComplaintManagementSystem.Frontend.Domain;

public static class AduanStatusHelper
{
    public const string Baru = "Baru";
    public const string DalamProses = "DalamProses";
    public const string Selesai = "Selesai";
    public const string Ditolak = "Ditolak";

    public static readonly IReadOnlyList<string> AllStatuses =
    [
        Baru,
        DalamProses,
        Selesai,
        Ditolak
    ];

    private static readonly string[] FromBaruTransitions = [DalamProses, Ditolak];
    private static readonly string[] FromDalamProsesTransitions = [Selesai, Ditolak];

    public static IReadOnlyList<string> GetAllowedNextStatuses(string? currentStatus)
    {
        return currentStatus switch
        {
            Baru => FromBaruTransitions,
            DalamProses => FromDalamProsesTransitions,
            _ => []
        };
    }

    public static bool RequiresCatatanAdmin(string? targetStatus)
    {
        return string.Equals(targetStatus, Ditolak, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsTerminal(string? status)
    {
        return string.Equals(status, Selesai, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(status, Ditolak, StringComparison.OrdinalIgnoreCase);
    }

    public static string GetDisplayLabel(string? status)
    {
        return status switch
        {
            Baru => "Baru",
            DalamProses => "Dalam Proses",
            Selesai => "Selesai",
            Ditolak => "Ditolak",
            _ => string.IsNullOrWhiteSpace(status) ? "Tidak Diketahui" : status
        };
    }

    public static string GetBadgeCssClass(string? status)
    {
        return status switch
        {
            Baru => "cms-badge cms-badge-baru",
            DalamProses => "cms-badge cms-badge-proses",
            Selesai => "cms-badge cms-badge-selesai",
            Ditolak => "cms-badge cms-badge-ditolak",
            _ => "cms-badge cms-badge-neutral"
        };
    }
}

