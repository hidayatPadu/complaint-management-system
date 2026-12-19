using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Configuration;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    [Required(ErrorMessage = "FileStorage:RootPath wajib ditetapkan")]
    public string RootPath { get; init; } = "AppData/AduanImages";

    [Range(1024, 20 * 1024 * 1024, ErrorMessage = "FileStorage:MaxFileSizeBytes mesti antara 1 KB hingga 20 MB")]
    public long MaxFileSizeBytes { get; init; } = 5 * 1024 * 1024;
}

