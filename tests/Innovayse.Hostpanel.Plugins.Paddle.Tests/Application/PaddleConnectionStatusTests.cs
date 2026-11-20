using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>The status the admin Test Connection button reads: a real authenticated call, so a wrong key never shows healthy.</summary>
public sealed class PaddleConnectionStatusTests
{
    /// <summary>The path of the cheap authenticated read.</summary>
    private const string ProbePath = "/event-types";

    /// <summary>A key Paddle accepts is healthy, and the call carries the key to the sandbox host.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AnAcceptedKey_IsHealthy()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, HttpStatusCode.OK, "{\"data\":[],\"meta\":{\"request_id\":\"r\"}}");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
        Assert.Equal("sandbox-api.paddle.com", sent.Host);
        Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A refused key is unavailable, and the detail names no key and no Paddle text.</summary>
    /// <param name="httpStatus">The status Paddle answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task GetStatusAsync_ARefusedKey_IsUnavailable(int httpStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, (HttpStatusCode)httpStatus, PaddleSamples.Error("authentication_failed"));

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains("refused the API key", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-DETAIL", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>An outage or a limit is unavailable, and is not read as a refused key.</summary>
    /// <param name="httpStatus">The status Paddle answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task GetStatusAsync_AnOutage_IsUnavailableAndNotARefusedKey(int httpStatus)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, ProbePath, (HttpStatusCode)httpStatus, "<html>down</html>");

        var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("refused the API key", report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("down", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A probe that gets no answer for thirty seconds on the gateway clock is unavailable.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoAnswerForThirtySeconds_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Stall(HttpMethod.Get, ProbePath);

        var pending = ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);
        harness.Time.Advance(TimeSpan.FromSeconds(30));
        var report = await pending;

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain("refused the API key", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A missing key, a mode that is not understood and a key of the other environment are unavailable and make no call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_BrokenSettings_AreUnavailableWithoutACall()
    {
        var noKey = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.ApiKey] = null });
        var badMode = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Mode] = "maybe" });
        var wrongEnvironment = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Mode] = "live" });

        foreach (var harness in new[] { noKey, badMode, wrongEnvironment })
        {
            var report = await ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);

            Assert.Equal(PluginHealth.Unavailable, report.Health);
            Assert.DoesNotContain(GatewayHarness.ApiKey, report.Detail, StringComparison.Ordinal);
            Assert.Empty(harness.Handler.Requests);
        }
    }
}
