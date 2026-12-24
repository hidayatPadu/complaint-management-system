namespace ComplaintManagementSystem.Backend.Models.Common;

public enum ResultErrorType
{
    None = 0,
    Validation = 1,
    Unauthorized = 2,
    NotFound = 3,
    Conflict = 4,
    ServiceUnavailable = 5
}
