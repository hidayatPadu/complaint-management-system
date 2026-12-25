namespace ComplaintManagementSystem.Backend.Configuration;

public static class AppPolicies
{
    public const string PelajarSah = "PelajarSah";
    public const string AdminSah = "AdminSah";

    public const string RolePelajar = "Pelajar";
    public const string RoleAdmin = "Admin";

    public const string AuthLoginRateLimit = "auth-login";
    public const string AuthRegisterRateLimit = "auth-register";
    public const string ApiGeneralRateLimit = "api-general";
    public const string AduanCreateRateLimit = "aduan-create";
    public const string HealthCheckRateLimit = "health-check";

    public const string FrontendCors = "frontend-cors";
}

