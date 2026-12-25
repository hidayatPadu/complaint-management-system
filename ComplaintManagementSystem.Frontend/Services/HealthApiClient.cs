using System.Net.Http.Json;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Serialization;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class HealthApiClient : IHealthApiClient
{
    private readonly HttpClient _httpClient;

    public HealthApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<ApiResult<DatabaseHealthResponseDto>> CheckDatabaseAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync("api/health/db", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<DatabaseHealthResponseDto>(response, cancellationToken);
            }

            DatabaseHealthResponseDto? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.DatabaseHealthResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<DatabaseHealthResponseDto>.Success(payload, response.StatusCode)
                : ApiResult<DatabaseHealthResponseDto>.Failure(response.StatusCode, "Respons kesihatan sistem tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<DatabaseHealthResponseDto>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }
}

