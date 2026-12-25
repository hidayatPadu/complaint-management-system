using System.Net;
using System.Text.Json;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Serialization;

namespace ComplaintManagementSystem.Frontend.Services;

internal static class ApiErrorParser
{
    public const string NetworkErrorMessage =
        "Tidak dapat menghubungi pelayan API. Pastikan backend sedang berjalan dan tetapan CORS membenarkan origin ini.";

    public static async Task<ApiResult<T>> ParseErrorAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        HttpStatusCode statusCode = response.StatusCode;
        int? retryAfterSeconds = TryParseRetryAfterSeconds(response);
        string rawBody = string.Empty;

        try
        {
            rawBody = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Abaikan kegagalan membaca badan ralat dan gunakan mesej lalai ikut kod status.
        }

        if (statusCode == HttpStatusCode.TooManyRequests)
        {
            RateLimitErrorResponseDto? rateLimit = TryDeserializeRateLimit(rawBody);
            int? waitSeconds = rateLimit?.RetryAfterSeconds ?? retryAfterSeconds;
            string detail = !string.IsNullOrWhiteSpace(rateLimit?.Detail)
                ? rateLimit.Detail
                : BuildDefaultMessage(statusCode, waitSeconds);

            return ApiResult<T>.Failure(statusCode, detail, retryAfterSeconds: waitSeconds);
        }

        if (statusCode == HttpStatusCode.ServiceUnavailable)
        {
            return ApiResult<T>.Failure(
                statusCode,
                BuildDefaultMessage(statusCode, retryAfterSeconds),
                retryAfterSeconds: retryAfterSeconds);
        }

        Dictionary<string, string[]> fieldErrors = new(StringComparer.OrdinalIgnoreCase);
        string? detailMessage = null;
        string? titleMessage = null;

        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            TryExtractProblemDetails(rawBody, fieldErrors, out titleMessage, out detailMessage);
        }

        string message = !string.IsNullOrWhiteSpace(detailMessage)
            ? detailMessage
            : !string.IsNullOrWhiteSpace(titleMessage) && fieldErrors.Count == 0
                ? titleMessage
                : BuildDefaultMessage(statusCode, retryAfterSeconds);

        return ApiResult<T>.Failure(statusCode, message, fieldErrors, retryAfterSeconds);
    }

    private static int? TryParseRetryAfterSeconds(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is TimeSpan delta)
        {
            return Math.Max(1, (int)Math.Ceiling(delta.TotalSeconds));
        }

        if (response.Headers.RetryAfter?.Date is DateTimeOffset date)
        {
            double seconds = (date - DateTimeOffset.UtcNow).TotalSeconds;
            return Math.Max(1, (int)Math.Ceiling(seconds));
        }

        return null;
    }

    private static RateLimitErrorResponseDto? TryDeserializeRateLimit(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(rawBody, FrontendJsonContext.Default.RateLimitErrorResponseDto);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void TryExtractProblemDetails(
        string rawBody,
        Dictionary<string, string[]> fieldErrors,
        out string? titleMessage,
        out string? detailMessage)
    {
        titleMessage = null;
        detailMessage = null;

        try
        {
            using JsonDocument document = JsonDocument.Parse(rawBody);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (document.RootElement.TryGetProperty("title", out JsonElement titleProp) &&
                titleProp.ValueKind == JsonValueKind.String)
            {
                titleMessage = titleProp.GetString();
            }

            if (document.RootElement.TryGetProperty("detail", out JsonElement detailProp) &&
                detailProp.ValueKind == JsonValueKind.String)
            {
                detailMessage = detailProp.GetString();
            }

            if (document.RootElement.TryGetProperty("errors", out JsonElement errorsProp) &&
                errorsProp.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in errorsProp.EnumerateObject())
                {
                    if (property.Value.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    List<string> messages = [];
                    foreach (JsonElement item in property.Value.EnumerateArray())
                    {
                        string? text = item.GetString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            messages.Add(text);
                        }
                    }

                    if (messages.Count > 0)
                    {
                        fieldErrors[property.Name] = [.. messages];
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Respons bukan JSON (contoh: teks kosong atau HTML proksi).
        }
    }

    private static string BuildDefaultMessage(HttpStatusCode statusCode, int? retryAfterSeconds)
    {
        return statusCode switch
        {
            HttpStatusCode.BadRequest => "Maklumat yang dihantar tidak sah. Sila semak semula borang.",
            HttpStatusCode.Unauthorized => "Sesi tidak sah atau telah tamat tempoh. Sila log masuk semula.",
            HttpStatusCode.Forbidden => "Anda tidak mempunyai kebenaran untuk mengakses sumber ini.",
            HttpStatusCode.NotFound => "Rekod yang diminta tidak dijumpai.",
            HttpStatusCode.Conflict => "Konflik data dikesan. Sila muat semula data terkini dan cuba semula.",
            HttpStatusCode.RequestEntityTooLarge => "Saiz fail yang dihantar melebihi had yang dibenarkan pelayan.",
            HttpStatusCode.TooManyRequests => retryAfterSeconds.HasValue
                ? $"Terlalu banyak permintaan. Sila cuba semula selepas {retryAfterSeconds.Value} saat."
                : "Terlalu banyak permintaan. Sila cuba semula sebentar lagi.",
            HttpStatusCode.ServiceUnavailable => retryAfterSeconds.HasValue
                ? $"Pelayan sedang sibuk. Sila cuba semula selepas {retryAfterSeconds.Value} saat."
                : "Pelayan tidak tersedia buat masa ini. Sila cuba semula sebentar lagi.",
            _ => $"Ralat pelayan berlaku (Kod {(int)statusCode})."
        };
    }
}

