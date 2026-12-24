using ComplaintManagementSystem.Backend.Data.Entities;

namespace ComplaintManagementSystem.Backend.Domain;

internal static class AduanStatusStateMachine
{
    public static string? ValidateTransition(StatusAduan currentStatus, StatusAduan targetStatus)
    {
        if (currentStatus == targetStatus)
        {
            return $"Status aduan sudah pun berada pada '{currentStatus}'.";
        }

        bool isAllowed = currentStatus switch
        {
            StatusAduan.Baru => targetStatus is StatusAduan.DalamProses or StatusAduan.Ditolak,
            StatusAduan.DalamProses => targetStatus is StatusAduan.Selesai or StatusAduan.Ditolak,
            StatusAduan.Selesai => false,
            StatusAduan.Ditolak => false,
            _ => false
        };

        if (isAllowed)
        {
            return null;
        }

        return currentStatus switch
        {
            StatusAduan.Selesai or StatusAduan.Ditolak =>
                $"Status akhir '{currentStatus}' tidak boleh ditukar kepada '{targetStatus}'.",
            _ =>
                $"Transisi status daripada '{currentStatus}' kepada '{targetStatus}' tidak dibenarkan."
        };
    }

    public static bool RequiresCatatanAdmin(StatusAduan targetStatus)
    {
        return targetStatus == StatusAduan.Ditolak;
    }
}

