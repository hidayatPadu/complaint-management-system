using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Configuration;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";
    public const long MultipartOverheadBytes = 1024 * 1024;

    [Required(ErrorMessage = "FileStorage:RootPath wajib ditetapkan")]
    public string RootPath { get; init; } = "AppData/AduanImages";

    [Range(1024, 20 * 1024 * 1024, ErrorMessage = "FileStorage:MaxFileSizeBytes mesti antara 1 KB hingga 20 MB")]
    public long MaxFileSizeBytes { get; init; } = 5 * 1024 * 1024;

    [Range(1, 64, ErrorMessage = "FileStorage:MaxConcurrentOperations mesti antara 1 hingga 64")]
    public int MaxConcurrentOperations { get; init; } = 8;

    [Range(100, 30000, ErrorMessage = "FileStorage:ConcurrencyAcquireTimeoutMs mesti antara 100 hingga 30000 ms")]
    public int ConcurrencyAcquireTimeoutMs { get; init; } = 5000;

    public long MaxMultipartRequestBytes => MaxFileSizeBytes + MultipartOverheadBytes;
}
