namespace ComplaintManagementSystem.Backend.Models.Common;

public sealed record ServiceResult<T>(
    bool IsSuccess,
    T? Value,
    ResultErrorType ErrorType,
    string? ErrorMessage,
    string? ErrorField = null)
{
    public static ServiceResult<T> Success(T value)
    {
        return new ServiceResult<T>(true, value, ResultErrorType.None, null);
    }

    public static ServiceResult<T> Validation(string errorMessage, string? errorField = null)
    {
        return new ServiceResult<T>(false, default, ResultErrorType.Validation, errorMessage, errorField);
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

    public static ServiceResult<T> ServiceUnavailable(string errorMessage)
    {
        return new ServiceResult<T>(false, default, ResultErrorType.ServiceUnavailable, errorMessage);
    }
}
