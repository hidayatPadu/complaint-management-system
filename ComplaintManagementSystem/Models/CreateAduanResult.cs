namespace ComplaintManagementSystem.Models;

public sealed record CreateAduanResult(
    bool IsSuccess,
    AduanResponse? Aduan,
    string? ErrorMessage)
{
    public static CreateAduanResult Success(AduanResponse aduan)
    {
        return new CreateAduanResult(true, aduan, null);
    }

    public static CreateAduanResult Failure(string errorMessage)
    {
        return new CreateAduanResult(false, null, errorMessage);
    }
}

