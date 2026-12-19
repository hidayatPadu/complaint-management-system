namespace ComplaintManagementSystem.Models.Common;

public sealed record ServiceResult<T>(
    bool IsSuccess,
    T? Value,
    ResultErrorType ErrorType,
    string? ErrorMessage)
{
    public static ServiceResult<T> Success(T value)
    {
        return new ServiceResult<T>(true, value, ResultErrorType.None, null);
    }

    public static ServiceResult<T> Validation(string errorMessage)
    {
        return new ServiceResult<T>(false, default, ResultErrorType.Validation, errorMessage);
    }

    public static ServiceResult<T> Unauthorized(string errorMessage = "Akses tidak dibenarkan.")
    {
        return new ServiceResult<T>(false, default, ResultErrorType.Unauthorized, errorMessage);
    }

    public static ServiceResult<T> NotFound(string errorMessage = "Rekod tidak dijumpai.")
    {
        return new ServiceResult<T>(false, default, ResultErrorType.NotFound, errorMessage);
    }

    public static ServiceResult<T> Conflict(string errorMessage)
    {
        return new ServiceResult<T>(false, default, ResultErrorType.Conflict, errorMessage);
    }
}

