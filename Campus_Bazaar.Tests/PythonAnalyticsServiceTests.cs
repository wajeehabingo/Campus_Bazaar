using System.Net;
using System.Text;
using Campus_Bazaar_v1.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Campus_Bazaar.Tests;

public class PythonAnalyticsServiceTests
{
    [Fact]
    public async Task ModerationReturnsAvailableForValidCleanResponse()
    {
        var service = CreateService("""
            {"isAppropriate":true,"isSpam":false,"confidence":0.95,"classificationLabel":"Clean"}
            """);

        var result = await service.ModerateMessageAsync("course notes");

        Assert.True(result.ServiceAvailable);
        Assert.True(result.IsAppropriate);
        Assert.Equal("Clean", result.ClassificationLabel);
    }

    [Fact]
    public async Task ModerationFailsClosedForMalformedResponse()
    {
        var service = CreateService("{");

        var result = await service.ModerateMessageAsync("course notes");

        Assert.False(result.ServiceAvailable);
        Assert.False(result.IsAppropriate);
    }

    [Fact]
    public async Task ModerationFailsClosedForIncompleteResponse()
    {
        var service = CreateService("{\"classificationLabel\":\"Clean\",\"confidence\":0.95}");

        var result = await service.ModerateMessageAsync("course notes");

        Assert.False(result.ServiceAvailable);
        Assert.False(result.IsAppropriate);
    }

    [Fact]
    public async Task ModerationFailsClosedWhenServiceReturnsAnError()
    {
        var service = CreateService("service unavailable", HttpStatusCode.ServiceUnavailable);

        var result = await service.ModerateMessageAsync("course notes");

        Assert.False(result.ServiceAvailable);
        Assert.False(result.IsAppropriate);
    }

    private static PythonAnalyticsService CreateService(string content, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var client = new HttpClient(new StaticResponseHandler(content, statusCode))
        {
            BaseAddress = new Uri("http://localhost/")
        };
        return new PythonAnalyticsService(client, NullLogger<PythonAnalyticsService>.Instance);
    }

    private sealed class StaticResponseHandler(string content, HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
        }
    }
}
