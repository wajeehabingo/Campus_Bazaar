using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Campus_Bazaar_v1.Services;

public class DuplicateCheckRequestDto
{
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("filename")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("threshold")]
    public double Threshold { get; set; } = 0.88;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("fileHash")]
    public string FileHash { get; set; } = string.Empty;

    [JsonPropertyName("departmentCode")]
    public string? DepartmentCode { get; set; }

    [JsonPropertyName("courseCode")]
    public string? CourseCode { get; set; }

    [JsonPropertyName("textContent")]
    public string? TextContent { get; set; }
}

public class DuplicateCheckResultDto
{
    [JsonPropertyName("isDuplicate")]
    public bool IsDuplicate { get; set; }

    [JsonPropertyName("similarityScore")]
    public double SimilarityScore { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("serviceAvailable")]
    public bool ServiceAvailable { get; set; } = true;
}

public class ModerationRequestDto
{
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

public class ModerationResponseDto
{
    [JsonRequired]
    [JsonPropertyName("isAppropriate")]
    public bool IsAppropriate { get; set; } = true;

    [JsonPropertyName("flagReason")]
    public string? FlagReason { get; set; }

    [JsonRequired]
    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonRequired]
    [JsonPropertyName("isSpam")]
    public bool IsSpam { get; set; }

    [JsonRequired]
    [JsonPropertyName("classificationLabel")]
    public string ClassificationLabel { get; set; } = "Clean";

    [JsonPropertyName("serviceAvailable")]
    public bool ServiceAvailable { get; set; } = true;
}

public class PythonAnalyticsService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PythonAnalyticsService> _logger;

    public PythonAnalyticsService(HttpClient httpClient, ILogger<PythonAnalyticsService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<DuplicateCheckResultDto> CheckDuplicateAsync(
        DuplicateCheckRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            request.Text = !string.IsNullOrWhiteSpace(request.TextContent)
                ? request.TextContent
                : $"{request.Title} {request.Description}".Trim();
        }

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "check-duplicate",
                request,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Python duplicate-check returned HTTP {(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            return await response.Content.ReadFromJsonAsync<DuplicateCheckResultDto>(
                cancellationToken: cancellationToken)
                ?? throw new HttpRequestException("Python duplicate-check returned an empty response.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python duplicate-check service returned an error.");
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Python duplicate-check service timed out.");
            throw new HttpRequestException("Python duplicate-check service timed out.", ex);
        }
    }

    public async Task<ModerationResponseDto> ModerateMessageAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "moderate",
                new ModerationRequestDto { Text = text },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Python moderation endpoint returned HTTP {StatusCode}; marking moderation unavailable.",
                    (int)response.StatusCode);

                return new ModerationResponseDto
                {
                    IsAppropriate = false,
                    IsSpam = false,
                    Confidence = 0,
                    ClassificationLabel = "ModerationUnavailable",
                    FlagReason = $"Moderation service returned HTTP {(int)response.StatusCode}.",
                    ServiceAvailable = false
                };
            }

            var result = await response.Content.ReadFromJsonAsync<ModerationResponseDto>(
                cancellationToken: cancellationToken);

            if (result == null ||
                result.Confidence is <= 0 or > 1 ||
                string.IsNullOrWhiteSpace(result.ClassificationLabel))
            {
                _logger.LogWarning("Python moderation service returned an invalid response.");
                return new ModerationResponseDto
                {
                    IsAppropriate = false,
                    IsSpam = false,
                    Confidence = 0,
                    ClassificationLabel = "ModerationUnavailable",
                    FlagReason = "The moderation service returned an invalid response.",
                    ServiceAvailable = false
                };
            }

            return result;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Python moderation service returned malformed JSON.");
            return new ModerationResponseDto
            {
                IsAppropriate = false,
                IsSpam = false,
                Confidence = 0,
                ClassificationLabel = "ModerationUnavailable",
                FlagReason = "The moderation service returned an invalid response.",
                ServiceAvailable = false
            };
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning(ex, "Python moderation service offline at /moderate; marking moderation unavailable.");
            return new ModerationResponseDto
            {
                IsAppropriate = false,
                IsSpam = false,
                Confidence = 0,
                ClassificationLabel = "ModerationUnavailable",
                FlagReason = "Python moderation service offline.",
                ServiceAvailable = false
            };
        }
    }
}
