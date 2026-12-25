using System.Net.Http.Json;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Serialization;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class AdminApiClient : IAdminApiClient
{
    private readonly HttpClient _httpClient;

    public AdminApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<ApiResult<PagedResponseDto<AdminAduanResponseDto>>> GetAllAduanPagedAsync(
        int page = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/aduan?page={Math.Max(1, page)}&pageSize={Math.Clamp(pageSize, 1, 50)}";
        if (!string.IsNullOrWhiteSpace(status))
        {
            url += $"&status={Uri.EscapeDataString(status.Trim())}";
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<PagedResponseDto<AdminAduanResponseDto>>(response, cancellationToken);
            }

            PagedResponseDto<AdminAduanResponseDto>? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.PagedResponseDtoAdminAduanResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<PagedResponseDto<AdminAduanResponseDto>>.Success(payload, response.StatusCode)
                : ApiResult<PagedResponseDto<AdminAduanResponseDto>>.Failure(response.StatusCode, "Respons senarai aduan admin tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<PagedResponseDto<AdminAduanResponseDto>>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>> GetAllAduanCursorAsync(
        string? cursor = null,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/aduan/cursor?pageSize={Math.Clamp(pageSize, 1, 50)}";
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            url += $"&cursor={Uri.EscapeDataString(cursor.Trim())}";
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            url += $"&status={Uri.EscapeDataString(status.Trim())}";
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<CursorPagedResponseDto<AdminAduanResponseDto>>(response, cancellationToken);
            }

            CursorPagedResponseDto<AdminAduanResponseDto>? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.CursorPagedResponseDtoAdminAduanResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>.Success(payload, response.StatusCode)
                : ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>.Failure(response.StatusCode, "Respons cursor aduan admin tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<AdminAduanResponseDto>> GetAduanByIdRujukanAsync(
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/aduan/{Uri.EscapeDataString(idRujukan.Trim())}";

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<AdminAduanResponseDto>(response, cancellationToken);
            }

            AdminAduanResponseDto? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.AdminAduanResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<AdminAduanResponseDto>.Success(payload, response.StatusCode)
                : ApiResult<AdminAduanResponseDto>.Failure(response.StatusCode, "Respons butiran aduan admin tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<AdminAduanResponseDto>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<ImageBinaryContent>> GetAduanGambarAsync(
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/aduan/{Uri.EscapeDataString(idRujukan.Trim())}/gambar";

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<ImageBinaryContent>(response, cancellationToken);
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            string contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
            return ApiResult<ImageBinaryContent>.Success(new ImageBinaryContent(bytes, contentType), response.StatusCode);
        }
        catch (HttpRequestException)
        {
            return ApiResult<ImageBinaryContent>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<AdminAduanResponseDto>> UpdateAduanStatusAsync(
        string idRujukan,
        UpdateAduanStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/aduan/{Uri.EscapeDataString(idRujukan.Trim())}/status";

        try
        {
            using HttpRequestMessage message = new(HttpMethod.Patch, url)
            {
                Content = JsonContent.Create(
                    request,
                    FrontendJsonContext.Default.UpdateAduanStatusRequestDto)
            };

            using HttpResponseMessage response = await _httpClient.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<AdminAduanResponseDto>(response, cancellationToken);
            }

            AdminAduanResponseDto? updated = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.AdminAduanResponseDto,
                cancellationToken);

            return updated is not null
                ? ApiResult<AdminAduanResponseDto>.Success(updated, response.StatusCode)
                : ApiResult<AdminAduanResponseDto>.Failure(response.StatusCode, "Respons kemas kini status aduan tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<AdminAduanResponseDto>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<PagedResponseDto<AdminPelajarResponseDto>>> GetStudentsPagedAsync(
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/students?page={Math.Max(1, page)}&pageSize={Math.Clamp(pageSize, 1, 50)}";

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<PagedResponseDto<AdminPelajarResponseDto>>(response, cancellationToken);
            }

            PagedResponseDto<AdminPelajarResponseDto>? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.PagedResponseDtoAdminPelajarResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<PagedResponseDto<AdminPelajarResponseDto>>.Success(payload, response.StatusCode)
                : ApiResult<PagedResponseDto<AdminPelajarResponseDto>>.Failure(response.StatusCode, "Respons senarai pelajar tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<PagedResponseDto<AdminPelajarResponseDto>>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>> GetStudentsCursorAsync(
        string? cursor = null,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/students/cursor?pageSize={Math.Clamp(pageSize, 1, 50)}";
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            url += $"&cursor={Uri.EscapeDataString(cursor.Trim())}";
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<CursorPagedResponseDto<AdminPelajarResponseDto>>(response, cancellationToken);
            }

            CursorPagedResponseDto<AdminPelajarResponseDto>? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.CursorPagedResponseDtoAdminPelajarResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>.Success(payload, response.StatusCode)
                : ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>.Failure(response.StatusCode, "Respons cursor pelajar tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<AdminPelajarResponseDto>> UpdateStudentStatusAsync(
        Guid pelajarId,
        UpdatePelajarStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/admin/students/{pelajarId}/status";

        try
        {
            using HttpRequestMessage message = new(HttpMethod.Patch, url)
            {
                Content = JsonContent.Create(
                    request,
                    FrontendJsonContext.Default.UpdatePelajarStatusRequestDto)
            };

            using HttpResponseMessage response = await _httpClient.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<AdminPelajarResponseDto>(response, cancellationToken);
            }

            AdminPelajarResponseDto? updated = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.AdminPelajarResponseDto,
                cancellationToken);

            return updated is not null
                ? ApiResult<AdminPelajarResponseDto>.Success(updated, response.StatusCode)
                : ApiResult<AdminPelajarResponseDto>.Failure(response.StatusCode, "Respons kemas kini status pelajar tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<AdminPelajarResponseDto>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }
}

