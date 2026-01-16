using System.Net;
#if NETFRAMEWORK
using System.Net.Http;
#endif
using System.Text;
using System.Text.Json;
using OpenFeature.Model;
using OpenFeature.Providers.Ofrep.Client;
using OpenFeature.Providers.Ofrep.Configuration;
using Xunit;

namespace OpenFeature.Providers.Ofrep.Test.Client;

/// <summary>
/// Tests to verify that evaluation context is properly serialized in the request body.
/// These tests reproduce a bug where the request body was empty despite providing context.
/// </summary>
public class EvaluationContextSerializationTests : IDisposable
{
    private readonly OfrepOptions _configuration = new("https://api.example.com/");

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Verifies that the evaluation context is properly serialized in the request body.
    /// This test reproduces a bug where the request body was empty despite providing context.
    /// </summary>
    [Fact]
    public async Task EvaluateFlag_WithContext_ShouldSerializeContextInRequestBody()
    {
        // Arrange
        string? capturedRequestBody = null;

        var handler = new BodyCapturingHttpMessageHandler(async request =>
        {
            // Capture the request body BEFORE creating a response
            capturedRequestBody = request.Content != null
                ? await request.Content.ReadAsStringAsync()
                : null;

            // Return a valid OFREP response
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"key":"test-flag","value":"test-value","variant":"test-variant","reason":"TARGETING_MATCH"}""",
                    Encoding.UTF8,
                    "application/json")
            };
            return response;
        });

        using var client = new OfrepClient(this._configuration, handler);

        var context = EvaluationContext.Builder()
            .SetTargetingKey("test-user-qa-001")
            .Set("userId", "user-qa-001")
            .Build();

        // Act
        var result = await client.EvaluateFlag("test-flag", "default", context);

        // Assert - The request body should NOT be empty
        Assert.NotNull(capturedRequestBody);
        Assert.NotEmpty(capturedRequestBody);

        // Parse and verify the structure
        using var doc = JsonDocument.Parse(capturedRequestBody);
        var root = doc.RootElement;

        Assert.True(root.TryGetProperty("context", out var contextElement),
            $"Request body should contain 'context' property. Actual body: {capturedRequestBody}");
        Assert.True(contextElement.TryGetProperty("targetingKey", out var targetingKey),
            "Context should contain 'targetingKey'");
        Assert.Equal("test-user-qa-001", targetingKey.GetString());
        Assert.True(contextElement.TryGetProperty("userId", out var userId),
            "Context should contain 'userId'");
        Assert.Equal("user-qa-001", userId.GetString());
    }

    [Fact]
    public async Task EvaluateFlag_WithEmptyContext_ShouldStillSendRequestBody()
    {
        // Arrange
        string? capturedRequestBody = null;

        var handler = new BodyCapturingHttpMessageHandler(async request =>
        {
            capturedRequestBody = request.Content != null
                ? await request.Content.ReadAsStringAsync()
                : null;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"key":"test-flag","value":"default","variant":"default","reason":"DEFAULT"}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        using var client = new OfrepClient(this._configuration, handler);

        // Act - Pass null context (should use EvaluationContext.Empty)
        var result = await client.EvaluateFlag("test-flag", "default", null);

        // Assert - Even with empty context, body should have the structure
        Assert.NotNull(capturedRequestBody);
        Assert.NotEmpty(capturedRequestBody);

        using var doc = JsonDocument.Parse(capturedRequestBody);
        var root = doc.RootElement;
        Assert.True(root.TryGetProperty("context", out _),
            $"Request body should contain 'context' property even when empty. Actual body: {capturedRequestBody}");
    }

    [Fact]
    public async Task EvaluateFlag_WithComplexContext_ShouldSerializeAllProperties()
    {
        // Arrange
        string? capturedRequestBody = null;

        var handler = new BodyCapturingHttpMessageHandler(async request =>
        {
            capturedRequestBody = request.Content != null
                ? await request.Content.ReadAsStringAsync()
                : null;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"key":"test-flag","value":"premium","variant":"premium","reason":"TARGETING_MATCH"}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        using var client = new OfrepClient(this._configuration, handler);

        var context = EvaluationContext.Builder()
            .SetTargetingKey("user-123")
            .Set("email", "test@example.com")
            .Set("age", 25)
            .Set("isPremium", true)
            .Set("score", 98.5)
            .Build();

        // Act
        var result = await client.EvaluateFlag("test-flag", "default", context);

        // Assert
        Assert.NotNull(capturedRequestBody);
        Assert.NotEmpty(capturedRequestBody);

        using var doc = JsonDocument.Parse(capturedRequestBody);
        var root = doc.RootElement;

        Assert.True(root.TryGetProperty("context", out var contextElement),
            $"Request body should contain 'context' property. Actual body: {capturedRequestBody}");

        // Verify all properties are present
        Assert.True(contextElement.TryGetProperty("targetingKey", out var targetingKey));
        Assert.Equal("user-123", targetingKey.GetString());

        Assert.True(contextElement.TryGetProperty("email", out var email));
        Assert.Equal("test@example.com", email.GetString());

        Assert.True(contextElement.TryGetProperty("age", out var age));
        Assert.Equal(25, age.GetInt32());

        Assert.True(contextElement.TryGetProperty("isPremium", out var isPremium));
        Assert.True(isPremium.GetBoolean());

        Assert.True(contextElement.TryGetProperty("score", out var score));
        Assert.Equal(98.5, score.GetDouble());
    }

    /// <summary>
    /// A custom HTTP message handler that captures the request body before returning a response.
    /// This is necessary because the default handler may not preserve the content after disposal.
    /// </summary>
    private class BodyCapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public BodyCapturingHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        {
            this._handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return this._handler(request);
        }
    }
}
