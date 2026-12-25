using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Serialization;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class StudentAduanApiClient : IStudentAduanApiClient
{
    private readonly HttpClient _httpClient;

    public StudentAduanApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<ApiResult<AduanResponseDto>> CreateAsync(
        string description,
        byte[]? imageBytes,
        string? imageFileName,
        string? imageContentType,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using MultipartFormDataContent form = new();
            form.Add(new StringContent(description, Encoding.UTF8), "description");

            if (imageBytes is { Length: > 0 })
            {
                ByteArrayContent imageContent = new(imageBytes);
                imageContent.Headers.ContentType = new MediaTypeHeaderValue(
                    string.IsNullOrWhiteSpace(imageContentType) ? "application/octet-stream" : imageContentType);

                string safeFileName = string.IsNullOrWhiteSpace(imageFileName) ? "gambar.png" : imageFileName;
                form.Add(imageContent, "gambar", safeFileName);
            }

            using HttpRequestMessage request = new(HttpMethod.Post, "api/student/aduan")
            {
                Content = form
            };

            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.Trim());
            }

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<AduanResponseDto>(response, cancellationToken);
            }

            AduanResponseDto? created = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.AduanResponseDto,
                cancellationToken);

            return created is not null
                ? ApiResult<AduanResponseDto>.Success(created, response.StatusCode)
                : ApiResult<AduanResponseDto>.Failure(response.StatusCode, "Respons penciptaan aduan tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<AduanResponseDto>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<PagedResponseDto<AduanResponseDto>>> GetPagedAsync(
        int page = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/student/aduan?page={Math.Max(1, page)}&pageSize={Math.Clamp(pageSize, 1, 50)}";
        if (!string.IsNullOrWhiteSpace(status))
        {
            url += $"&status={Uri.EscapeDataString(status.Trim())}";
        }

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<PagedResponseDto<AduanResponseDto>>(response, cancellationToken);
            }

            PagedResponseDto<AduanResponseDto>? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.PagedResponseDtoAduanResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<PagedResponseDto<AduanResponseDto>>.Success(payload, response.StatusCode)
                : ApiResult<PagedResponseDto<AduanResponseDto>>.Failure(response.StatusCode, "Respons senarai aduan tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<PagedResponseDto<AduanResponseDto>>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<CursorPagedResponseDto<AduanResponseDto>>> GetCursorAsync(
        string? cursor = null,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/student/aduan/cursor?pageSize={Math.Clamp(pageSize, 1, 50)}";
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
                return await ApiErrorParser.ParseErrorAsync<CursorPagedResponseDto<AduanResponseDto>>(response, cancellationToken);
            }

            CursorPagedResponseDto<AduanResponseDto>? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.CursorPagedResponseDtoAduanResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<CursorPagedResponseDto<AduanResponseDto>>.Success(payload, response.StatusCode)
                : ApiResult<CursorPagedResponseDto<AduanResponseDto>>.Failure(response.StatusCode, "Respons cursor aduan tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<CursorPagedResponseDto<AduanResponseDto>>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<AduanResponseDto>> GetByIdRujukanAsync(
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/student/aduan/{Uri.EscapeDataString(idRujukan.Trim())}";

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return await ApiErrorParser.ParseErrorAsync<AduanResponseDto>(response, cancellationToken);
            }

            AduanResponseDto? payload = await response.Content.ReadFromJsonAsync(
                FrontendJsonContext.Default.AduanResponseDto,
                cancellationToken);

            return payload is not null
                ? ApiResult<AduanResponseDto>.Success(payload, response.StatusCode)
                : ApiResult<AduanResponseDto>.Failure(response.StatusCode, "Respons butiran aduan tidak sah.");
        }
        catch (HttpRequestException)
        {
            return ApiResult<AduanResponseDto>.NetworkError(ApiErrorParser.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<ImageBinaryContent>> GetGambarAsync(
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        string url = $"api/student/aduan/{Uri.EscapeDataString(idRujukan.Trim())}/gambar";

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
}

