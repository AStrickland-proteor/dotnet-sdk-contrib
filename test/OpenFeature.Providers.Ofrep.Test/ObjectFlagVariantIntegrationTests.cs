using System.Net;
#if NETFRAMEWORK
using System.Net.Http;
#endif
using System.Text;
using OpenFeature.Model;
using OpenFeature.Providers.Ofrep.Client;
using OpenFeature.Providers.Ofrep.Configuration;
using Xunit;

namespace OpenFeature.Providers.Ofrep.Test;

/// <summary>
/// Integration tests to verify that the variant field is properly deserialized 
/// for object flag evaluations through the full provider stack.
/// </summary>
public class ObjectFlagVariantIntegrationTests : IDisposable
{
    private OfrepProvider? _provider;
    private readonly OfrepOptions _configuration = new("http://localhost:8080/");

    public void Dispose()
    {
        this._provider?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Verifies that the variant field is properly returned for object flag evaluations
    /// when going through the full provider stack with an actual HTTP response.
    /// </summary>
    [Fact]
    public async Task ResolveStructureValueAsync_ShouldReturnVariant_WhenServerReturnsVariant()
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

        this._provider = this.CreateProviderWithHandler(handler);

        var context = EvaluationContext.Builder()
            .SetTargetingKey("device-beta-001")
            .Set("deviceSerial", "device-beta-001")
            .Build();

        var defaultValue = new Value();

        // Act
        var result = await this._provider.ResolveStructureValueAsync(
            "test-feature-config", defaultValue, context);

        // Assert - Variant should NOT be empty
        Assert.NotNull(result.Variant);
        Assert.NotEmpty(result.Variant);
        Assert.Equal("advanced", result.Variant);
    }

    [Fact]
    public async Task ResolveStructureValueAsync_WithBasicVariant_ShouldReturnVariant()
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

        this._provider = this.CreateProviderWithHandler(handler);

        var defaultValue = new Value();

        // Act
        var result = await this._provider.ResolveStructureValueAsync(
            "test-feature-config", defaultValue, null);

        // Assert
        Assert.Equal("basic", result.Variant);
    }

    [Fact]
    public async Task ResolveStringValueAsync_ShouldReturnVariant_ForComparison()
    {
        // Arrange - String flags should work - this is for comparison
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

        this._provider = this.CreateProviderWithHandler(handler);

        // Act
        var result = await this._provider.ResolveStringValueAsync(
            "test-theme", "light", null);

        // Assert - String flag variant works
        Assert.Equal("dark", result.Variant);
    }

    private OfrepProvider CreateProviderWithHandler(HttpMessageHandler handler)
    {
        var client = new OfrepClient(this._configuration, handler);
        var provider = new OfrepProvider(this._configuration);

        // Use reflection to replace the private _client field with our client
        var clientField = typeof(OfrepProvider).GetField("_client",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        clientField?.SetValue(provider, client);

        return provider;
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
