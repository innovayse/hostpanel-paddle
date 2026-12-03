using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Application;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>How the settings of the plugin choose the environment, the currency and what is required.</summary>
public sealed class PaddleConfigurationTests
{
    /// <summary>Sandbox mode calls the sandbox host, live mode the live host.</summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="host">The host the plugin must call.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", "sandbox-api.paddle.com")]
    [InlineData("live", "api.paddle.com")]
    [InlineData("LIVE", "api.paddle.com")]
    [InlineData(null, "sandbox-api.paddle.com")]
    [InlineData("", "sandbox-api.paddle.com")]
    public async Task Mode_ChoosesTheEnvironment(string? mode, string host)
    {
        var settings = new Dictionary<string, string?> { [PaddleConfigKeys.Mode] = mode };
        if (string.Equals(mode, "live", StringComparison.OrdinalIgnoreCase))
        {
            settings[PaddleConfigKeys.ApiKey] = "pdl_live_apikey_test";
        }

        var harness = new GatewayHarness(settings);
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("ready"));

        await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.NotEmpty(harness.Handler.Requests);
        Assert.All(harness.Handler.Requests, r => Assert.Equal(host, r.Host));
    }

    /// <summary>A mode that is neither sandbox nor live is refused instead of guessed, so live money is never reached by a typo.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Mode_RefusesAnUnknownValue()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Mode] = "production" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A key that does not positively belong to the environment of the mode, whether of the other environment or of no known one, is refused before anything is sent, and the message never carries the key.</summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="apiKey">The API key that does not suit the mode.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("live", "pdl_sdbx_apikey_secret-VALUE")]
    [InlineData("sandbox", "pdl_live_apikey_secret-VALUE")]
    [InlineData(null, "pdl_live_apikey_secret-VALUE")]
    [InlineData("sandbox", "unknown-prefix-secret-VALUE")]
    [InlineData("live", "unknown-prefix-secret-VALUE")]
    public async Task ApiKey_MustBelongToTheConfiguredMode(string? mode, string apiKey)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Mode] = mode, [PaddleConfigKeys.ApiKey] = apiKey });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.DoesNotContain("secret-VALUE", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The API key is required before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ApiKey_IsRequired()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.ApiKey] = null });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Contains(PaddleConfigKeys.ApiKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The currency setting decides the numeric code the host compares invoices against.</summary>
    /// <param name="alpha">The currency setting.</param>
    /// <param name="numeric">The expected numeric code.</param>
    [Theory]
    [InlineData("USD", "840")]
    [InlineData("eur", "978")]
    [InlineData("JPY", "392")]
    [InlineData(null, "840")]
    public void CurrencyCode_FollowsTheSetting(string? alpha, string numeric)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Currency] = alpha });

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
    }

    /// <summary>Every currency Paddle supports is accepted whatever the setting; any other one is not offered Paddle.</summary>
    [Fact]
    public void AcceptsCurrency_IsTrueForEverySupportedCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Currency] = "EUR" });
        IPaymentPlugin plugin = harness.Gateway;

        Assert.True(plugin.AcceptsCurrency("978"));
        Assert.True(plugin.AcceptsCurrency("840"));
        Assert.True(plugin.AcceptsCurrency("392"));
        Assert.False(plugin.AcceptsCurrency("051"));
        Assert.False(plugin.AcceptsCurrency("EUR"));
        Assert.False(plugin.AcceptsCurrency(string.Empty));
    }

    /// <summary>A currency the plugin does not charge in is refused when the plugin is used.</summary>
    [Fact]
    public void CurrencyCode_RefusesAnUnsupportedCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Currency] = "AMD" });

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>The plugin id matches the manifest id, which is also the middle segment of every setting key.</summary>
    [Fact]
    public void PluginId_IsPaddle()
    {
        Assert.Equal("paddle", PaddlePaymentGateway.PluginId);
    }
}
