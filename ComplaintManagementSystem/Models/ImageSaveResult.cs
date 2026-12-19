namespace ComplaintManagementSystem.Models;

public sealed record ImageSaveResult(
    bool IsSuccess,
    string? StorageKey,
    string? ContentType,
    string? ErrorMessage)
{
    public static ImageSaveResult Success(string storageKey, string contentType)
    {
        return new ImageSaveResult(true, storageKey, contentType, null);
    }

    public static ImageSaveResult Failure(string errorMessage)
    {
        return new ImageSaveResult(false, null, null, errorMessage);
    }
}

