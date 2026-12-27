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
    [JsonPropertyName("is_duplicate")]
    public bool IsDuplicate { get; set; }

    [JsonPropertyName("similarity_score")]
    public double SimilarityScore { get; set; }

    [JsonPropertyName("matched_filename")]
    public string? MatchedFilename { get; set; }

    [JsonPropertyName("matched_department")]
    public string? MatchedDepartment { get; set; }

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
    private readonly string? _internalApiKey;

    public PythonAnalyticsService(
        HttpClient httpClient,
        ILogger<PythonAnalyticsService> logger,
        IConfiguration? configuration = null)
    {
        _httpClient = httpClient;
        _logger = logger;
        _internalApiKey = configuration?["PythonAnalytics:InternalKey"];
    }

    private void ApplyInternalKeyHeader(HttpRequestMessage message)
    {
        if (!string.IsNullOrWhiteSpace(_internalApiKey))
        {
            message.Headers.TryAddWithoutValidation("X-Internal-Api-Key", _internalApiKey);
        }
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
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "check-duplicate")
            {
                Content = JsonContent.Create(request)
            };
            ApplyInternalKeyHeader(httpRequest);
            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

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
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "moderate")
            {
                Content = JsonContent.Create(new ModerationRequestDto { Text = text })
            };
            ApplyInternalKeyHeader(httpRequest);
            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);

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

    public async Task<JsonElement?> AnalyzeUploadAsync(
        byte[] fileBytes,
        string fileName,
        string? title,
        string? department,
        string? category,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(fileBytes);
            content.Add(fileContent, "file", string.IsNullOrWhiteSpace(fileName) ? "document.pdf" : fileName);
            content.Add(new StringContent(title ?? string.Empty), "title");
            content.Add(new StringContent(department ?? string.Empty), "department");
            content.Add(new StringContent(category ?? string.Empty), "category");

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "analyze-upload")
            {
                Content = content
            };
            ApplyInternalKeyHeader(httpRequest);
            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Python analyze-upload returned HTTP {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            using var doc = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            return doc.RootElement.Clone();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning(ex, "Python analyze-upload service is unavailable.");
            return null;
        }
    }
}
