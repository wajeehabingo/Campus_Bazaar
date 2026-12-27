using Campus_Bazaar_v1.Services;
using System.Net.Http.Json;
using System.Text.Json;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize]
public class AiAssistantController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AiAssistantController> _logger;

    public AiAssistantController(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AiAssistantController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("health")]
    [AllowAnonymous]
    public async Task<IActionResult> Health(CancellationToken cancellationToken)
    {
        var baseUrl = _configuration["PythonAnalytics:BaseUrl"] ?? "http://localhost:8000";
        var endpoint = new Uri(new Uri(baseUrl.EndsWith("/") ? baseUrl : baseUrl + "/"), "");

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            var client = _httpClientFactory.CreateClient();
            using var response = await client.GetAsync(endpoint, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    status = "offline",
                    indexed_chunks = 0
                });
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;
            var indexedChunks = root.TryGetProperty("indexed_chunks", out var chunksElem) && chunksElem.TryGetInt32(out var count)
                ? count
                : 0;
            return Ok(new
            {
                success = true,
                status = "online",
                indexed_chunks = indexedChunks
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                success = false,
                status = "offline",
                indexed_chunks = 0
            });
        }
    }

    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] AiAskRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 5000)
        {
            return BadRequest(new
            {
                success = false,
                message = "Question must contain between 1 and 5000 characters.",
                data = (object?)null,
                errors = new[] { "Provide a valid question." }
            });
        }

        var question = request.Question.Trim();
        var courseContext = string.IsNullOrWhiteSpace(request.CourseContext)
            ? question
            : $"Course: {request.CourseContext.Trim()}\n{question}";
        if (courseContext.Length > 5000)
        {
            return BadRequest(new
            {
                success = false,
                message = "Question and course context exceed the maximum length.",
                data = (object?)null,
                errors = Array.Empty<string>()
            });
        }

        var baseUrl = _configuration["PythonAnalytics:BaseUrl"] ?? "http://localhost:8000";
        var endpoint = new Uri(new Uri(baseUrl.EndsWith("/") ? baseUrl : baseUrl + "/"), "ask-ai");
        var department = string.IsNullOrWhiteSpace(request.DepartmentCode)
            ? "ALL"
            : DepartmentCodeHelper.NormalizeCode(request.DepartmentCode);

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(60));
            var client = _httpClientFactory.CreateClient();
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(new
                {
                    question = courseContext,
                    department,
                    top_k = 4
                })
            };
            var internalKey = _configuration["PythonAnalytics:InternalKey"];
            if (!string.IsNullOrWhiteSpace(internalKey))
            {
                httpRequest.Headers.TryAddWithoutValidation("X-Internal-Api-Key", internalKey);
            }
            using var response = await client.SendAsync(httpRequest, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("ML AI service returned HTTP {StatusCode}.", (int)response.StatusCode);
                var statusCode = (int)response.StatusCode >= 500
                    ? StatusCodes.Status503ServiceUnavailable
                    : StatusCodes.Status400BadRequest;
                return StatusCode(statusCode, new
                {
                    success = false,
                    message = "The AI service could not answer this question.",
                    data = (object?)null,
                    errors = new[] { "Please check the question and try again later." }
                });
            }

            using var document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var root = document.RootElement;
            if (!root.TryGetProperty("answer", out var answerElement) ||
                answerElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(answerElement.GetString()))
            {
                _logger.LogWarning("ML AI service returned an empty answer.");
                return StatusCode(StatusCodes.Status502BadGateway, new
                {
                    success = false,
                    message = "The AI service returned an empty answer.",
                    data = (object?)null,
                    errors = Array.Empty<string>()
                });
            }

            var provider = root.TryGetProperty("mode", out var modeElement) && modeElement.ValueKind == JsonValueKind.String
                ? modeElement.GetString() ?? "ML/RAG"
                : "ML/RAG";
            return Ok(new
            {
                success = true,
                message = "AI response generated.",
                data = new
                {
                    answer = answerElement.GetString(),
                    provider,
                    usedFallback = provider.Contains("General LLM", StringComparison.OrdinalIgnoreCase),
                    disclaimer = "Verify specific exam or policy details against official department notices.",
                    sources = root.TryGetProperty("sources", out var sourcesElement)
                        ? sourcesElement.Clone()
                        : JsonSerializer.SerializeToElement(Array.Empty<string>())
                },
                errors = Array.Empty<string>()
            });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("ML AI service timed out.");
            return StatusCode(StatusCodes.Status504GatewayTimeout, new
            {
                success = false,
                message = "The AI service timed out. Please try again.",
                data = (object?)null,
                errors = Array.Empty<string>()
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Could not reach the ML AI service.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                success = false,
                message = "The AI service is unavailable. Please try again later.",
                data = (object?)null,
                errors = Array.Empty<string>()
            });
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "ML AI service returned invalid JSON.");
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                success = false,
                message = "The AI service returned an invalid response.",
                data = (object?)null,
                errors = Array.Empty<string>()
            });
        }
    }
}