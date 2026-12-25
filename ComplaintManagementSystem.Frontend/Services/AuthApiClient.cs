using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Serialization;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class AuthApiClient : IAuthApiClient
{
    private readonly HttpClient _httpClient;

    public AuthApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<ApiResult<AuthTokenResponseDto<PelajarProfileDto>>> RegisterStudentAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync(
            "api/student/register",
            request,
            FrontendJsonContext.Default.RegisterRequestDto,
            FrontendJsonContext.Default.AuthTokenResponseDtoPelajarProfileDto,
            cancellationToken);
    }

    public Task<ApiResult<AuthTokenResponseDto<PelajarProfileDto>>> LoginStudentAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync(
            "api/student/login",
            request,
            FrontendJsonContext.Default.LoginRequestDto,
            FrontendJsonContext.Default.AuthTokenResponseDtoPelajarProfileDto,
            cancellationToken);
    }

    public Task<ApiResult<AuthTokenResponseDto<AdminProfileDto>>> LoginAdminAsync(
        AdminLoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync(
            "api/admin/login",
            request,
            FrontendJsonContext.Default.AdminLoginRequestDto,
            FrontendJsonContext.Default.AuthTokenResponseDtoAdminProfileDto,
            cancellationToken);
    }

    private async Task<ApiResult<TResponse>> PostJsonAsync<TRequest, TResponse>(
        string relativeUrl,
        TRequest payload,
        JsonTypeInfo<TRequest> requestTypeInfo,
        JsonTypeInfo<TResponse> responseTypeInfo,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient.PostAsJsonAsync(
                relativeUrl,
                payload,
                requestTypeInfo,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<TResponse>(response, cancellationToken);
            }

            TResponse? data = await response.Content.ReadFromJsonAsync(responseTypeInfo, cancellationToken);
            return data is not null
                ? ApiResult<TResponse>.Success(data, response.StatusCode)
                : ApiResult<TResponse>.Failure(response.StatusCode, "Respons pengesahan tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<TResponse>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }
}

