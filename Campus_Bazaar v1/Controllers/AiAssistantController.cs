using Campus_Bazaar_v1.Services;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/ai")]
[AllowAnonymous]
public class AiAssistantController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AiAssistantController> _logger;

    private const string SystemPrompt =
        "You are the Campus Bazaar academic study assistant for students across DS, SE, BDA, and APC departments. " +
        "Provide clear, structured, accurate academic explanations and study help. " +
        "If campus-specific schedules, exam dates, or unverified facts are unknown or missing from context, explicitly state your uncertainty rather than guessing.";

    public AiAssistantController(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AiAssistantController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] AiAskRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new
            {
                success = false,
                message = "Question cannot be empty.",
                data = (object?)null,
                errors = new[] { "Provide a non-empty question in 'question'." }
            });
        }

        var question = request.Question.Trim();
        var contextPrefix = string.Join(" | ", new[]
        {
            string.IsNullOrWhiteSpace(request.DepartmentCode) ? null : $"Dept: {DepartmentCodeHelper.NormalizeCode(request.DepartmentCode)}",
            string.IsNullOrWhiteSpace(request.CourseContext) ? null : $"Course: {request.CourseContext.Trim()}"
        }.Where(s => s != null));

        var userPrompt = string.IsNullOrWhiteSpace(contextPrefix)
            ? question
            : $"[{contextPrefix}] {question}";

        // Check environment / configuration keys safely (never hardcoded)
        var groqKey = _configuration["Groq:ApiKey"] ?? Environment.GetEnvironmentVariable("GROQ_API_KEY");
        var openAiKey = _configuration["OpenAI:ApiKey"]
            ?? _configuration["AiAssistant:ApiKey"]
            ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY")
            ?? Environment.GetEnvironmentVariable("AI_ASSISTANT_API_KEY");

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(8));

            if (!string.IsNullOrWhiteSpace(groqKey))
            {
                var endpoint = _configuration["Groq:Endpoint"] ?? "https://api.groq.com/openai/v1/chat/completions";
                var model = _configuration["Groq:Model"] ?? "llama-3.1-8b-instant";
                var answer = await CallOpenAiCompatibleChatAsync(endpoint, groqKey, model, userPrompt, cts.Token);
                return Ok(new
                {
                    success = true,
                    message = "AI response generated.",
                    data = new AiAskResponseDto
                    {
                        Answer = answer,
                        Provider = "Groq",
                        UsedFallback = false,
                        Disclaimer = "Verify specific exam or policy details against official department notices."
                    },
                    errors = Array.Empty<string>()
                });
            }

            if (!string.IsNullOrWhiteSpace(openAiKey))
            {
                var endpoint = _configuration["AiAssistant:Endpoint"] ?? "https://api.openai.com/v1/chat/completions";
                var model = _configuration["AiAssistant:Model"] ?? "gpt-4o-mini";
                var answer = await CallOpenAiCompatibleChatAsync(endpoint, openAiKey, model, userPrompt, cts.Token);
                return Ok(new
                {
                    success = true,
                    message = "AI response generated.",
                    data = new AiAskResponseDto
                    {
                        Answer = answer,
                        Provider = "OpenAICompatible",
                        UsedFallback = false,
                        Disclaimer = "Verify specific exam or policy details against official department notices."
                    },
                    errors = Array.Empty<string>()
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI assistant external call timed out or failed; returning safe fallback.");
        }

        var fallbackAnswer =
            $"I don't have access to a live external LLM right now to verify every specific detail for \"{question}\". " +
            "For general study guidance: break the topic into core definitions, key steps/formulas, and a worked example, and check your course notes or faculty mentor for official academic specifics.";

        return Ok(new
        {
            success = true,
            message = "Fallback study response returned.",
            data = new AiAskResponseDto
            {
                Answer = fallbackAnswer,
                Provider = "SafeFallback",
                UsedFallback = true,
                Disclaimer = "External LLM key/service unavailable; general academic fallback provided."
            },
            errors = Array.Empty<string>()
        });
    }

    private async Task<string> CallOpenAiCompatibleChatAsync(
        string endpoint,
        string apiKey,
        string model,
        string prompt,
        CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var payload = new
        {
            model,
            messages = new[]
            {
                new { role = "system", content = SystemPrompt },
                new { role = "user", content = prompt }
            },
            temperature = 0.3
        };

        using var resp = await client.PostAsJsonAsync(endpoint, payload, ct);
        resp.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        return string.IsNullOrWhiteSpace(content)
            ? "No response content was returned by the model."
            : content.Trim();
    }
}