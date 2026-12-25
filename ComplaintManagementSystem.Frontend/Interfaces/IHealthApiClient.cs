using ComplaintManagementSystem.Frontend.Models.Common;

namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface IHealthApiClient
{
    Task<ApiResult<DatabaseHealthResponseDto>> CheckDatabaseAsync(CancellationToken cancellationToken = default);
}

