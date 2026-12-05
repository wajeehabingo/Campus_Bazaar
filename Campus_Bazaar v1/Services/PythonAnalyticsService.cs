using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Campus_Bazaar_v1.Services;

public class DuplicateCheckRequestDto
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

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
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "/api/check-duplicate",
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
}