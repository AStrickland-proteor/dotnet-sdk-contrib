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
/// Tests to verify that the variant field is properly deserialized for object flag evaluations.
/// These tests reproduce a bug where the variant was empty for object flags.
/// </summary>
public class ObjectFlagVariantTests : IDisposable
{
    private readonly OfrepOptions _configuration = new("https://api.example.com/");

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Verifies that the variant field is properly deserialized for object flag evaluations.
    /// This test reproduces a bug where the variant was empty for object flags.
    /// </summary>
    [Fact]
    public async Task EvaluateObjectFlag_ShouldReturnVariant()
    {
        // Arrange
        var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                        "key": "test-feature-config",
                        "value": {
                            "features": ["view", "edit", "delete"],
                            "maxItems": 100
                        },
                        "reason": "TARGETING_MATCH",
                        "variant": "advanced",
                        "metadata": {}
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
            return Task.FromResult(response);
        });

        using var client = new OfrepClient(this._configuration, handler);

        var context = EvaluationContext.Builder()
            .SetTargetingKey("device-beta-001")
            .Set("deviceSerial", "device-beta-001")
            .Build();

        // Act - Evaluate as object type (simulating what ResolveStructureValueAsync does)
        var result = await client.EvaluateFlag<object?>("test-feature-config", null, context);

        // Assert - Variant should NOT be empty
        Assert.NotNull(result.Variant);
        Assert.NotEmpty(result.Variant);
        Assert.Equal("advanced", result.Variant);
    }

    [Fact]
    public async Task EvaluateObjectFlag_WithBasicVariant_ShouldReturnVariant()
    {
        // Arrange
        var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                        "key": "test-feature-config",
                        "value": {
                            "features": ["view"],
                            "maxItems": 10
                        },
                        "reason": "DEFAULT",
                        "variant": "basic",
                        "metadata": {}
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
            return Task.FromResult(response);
        });

        using var client = new OfrepClient(this._configuration, handler);

        // Act
        var result = await client.EvaluateFlag<object?>("test-feature-config", null, null);

        // Assert
        Assert.Equal("basic", result.Variant);
    }

    [Fact]
    public async Task EvaluateStringFlag_ShouldReturnVariant_ForComparison()
    {
        // Arrange - This should already work, included for comparison
        var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                        "key": "test-theme",
                        "value": "dark",
                        "reason": "TARGETING_MATCH",
                        "variant": "dark",
                        "metadata": {}
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
            return Task.FromResult(response);
        });

        using var client = new OfrepClient(this._configuration, handler);

        // Act
        var result = await client.EvaluateFlag("test-theme", "light", null);

        // Assert - String flag variant works
        Assert.Equal("dark", result.Variant);
    }

    private class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public MockHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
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
