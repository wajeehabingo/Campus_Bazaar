using System.Net.Http.Json;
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
    [JsonPropertyName("isAppropriate")]
    public bool IsAppropriate { get; set; } = true;

    [JsonPropertyName("flagReason")]
    public string? FlagReason { get; set; }

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("isSpam")]
    public bool IsSpam { get; set; }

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
                _logger.LogWarning(
                    "Python duplicate-check returned HTTP {StatusCode}; falling back to SHA-256 only.",
                    (int)response.StatusCode);

                return new DuplicateCheckResultDto
                {
                    IsDuplicate = false,
                    SimilarityScore = 0,
                    Reason = $"Python service returned {(int)response.StatusCode} (fallback used).",
                    ServiceAvailable = false
                };
            }

            var result = await response.Content.ReadFromJsonAsync<DuplicateCheckResultDto>(
                cancellationToken: cancellationToken);

            return result ?? new DuplicateCheckResultDto
            {
                IsDuplicate = false,
                SimilarityScore = 0,
                Reason = "Empty response from Python service (fallback used).",
                ServiceAvailable = false
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            _logger.LogWarning(ex, "Python duplicate-check service unavailable; continuing with SHA-256 check only.");
            return new DuplicateCheckResultDto
            {
                IsDuplicate = false,
                SimilarityScore = 0,
                Reason = "Python service offline; fallback to SHA-256 duplicate check.",
                ServiceAvailable = false
            };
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

            if (result == null)
            {
                return new ModerationResponseDto
                {
                    IsAppropriate = false,
                    IsSpam = false,
                    Confidence = 0,
                    ClassificationLabel = "ModerationUnavailable",
                    FlagReason = "Empty response from moderation service.",
                    ServiceAvailable = false
                };
            }

            if (string.IsNullOrWhiteSpace(result.ClassificationLabel))
            {
                if (result.IsSpam) result.ClassificationLabel = "Spam";
                else if (!result.IsAppropriate) result.ClassificationLabel = "Inappropriate";
                else result.ClassificationLabel = "Clean";
            }

            result.ServiceAvailable = true;
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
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
