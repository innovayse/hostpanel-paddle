using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>
/// The webhook as the host delivers it: a callback call with the raw body bytes and the headers, answered with a plain
/// acknowledgement. A delivery with a valid, fresh signature is acknowledged, a forged, altered or stale one is refused,
/// and nothing in the event is stored or acted on, because payments settle through the status call.
/// </summary>
public class PaddleWebhookEndpointTests
{
    /// <summary>A transaction completed event written with spacing the plugin must not disturb.</summary>
    private const string CompletedEvent =
        "{ \"event_id\" : \"evt_01h8\", \"event_type\":\"transaction.completed\",\n"
        + "  \"data\":{\"id\":\"" + PaddleSamples.TransactionId + "\",\"status\":\"completed\"} }";

    /// <summary>The Unix time of the harness clock.</summary>
    private static readonly long Ts = GatewayHarness.Now.ToUnixTimeSeconds();

    /// <summary>The plugin store the call carries.</summary>
    private readonly FakePluginStore _store = new();

    /// <summary>Builds the callback call the host would forward.</summary>
    /// <param name="body">The raw body bytes.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> to sign the body genuinely.</param>
    /// <param name="sendSignature">Whether the signature header is sent at all.</param>
    /// <param name="area">The area the call is made through.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <returns>The call.</returns>
    private PluginCall CallWith(
        byte[] body,
        string? signature = null,
        bool sendSignature = true,
        PluginArea area = PluginArea.Callback,
        string route = "/webhook")
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = ["application/json"],
        };
        if (sendSignature)
        {
            headers["paddle-signature"] = [signature ?? PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts, body)];
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = new FakePluginHost(),
            Store = _store,
            Headers = headers,
            Body = body,
            ContentType = "application/json",
        };
    }

    /// <summary>Builds the callback call for a text body sent as UTF-8.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> to sign the body genuinely.</param>
    /// <param name="sendSignature">Whether the signature header is sent at all.</param>
    /// <param name="area">The area the call is made through.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <returns>The call.</returns>
    private PluginCall CallWith(
        string body,
        string? signature = null,
        bool sendSignature = true,
        PluginArea area = PluginArea.Callback,
        string route = "/webhook")
    {
        return CallWith(Encoding.UTF8.GetBytes(body), signature, sendSignature, area, route);
    }

    /// <summary>Reads the text of a raw reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>A genuine delivery is acknowledged with a plain 200; nothing is stored and Paddle is not called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AcknowledgesAGenuineDelivery()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("OK", TextOf(reply));
        Assert.Equal(0, _store.Writes);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A body that is not valid UTF-8 is verified over its exact bytes, so a genuine one is acknowledged and an altered one refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_VerifiesTheRawBytesOfABodyThatIsNotUtf8()
    {
        var harness = new GatewayHarness();
        byte[] body = [0x7B, 0xFF, 0xFE, 0x80, 0x7D];
        var signature = PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts, body);
        byte[] altered = [0x7B, 0xFF, 0xFE, 0x81, 0x7D];

        var genuine = await harness.Gateway.HandleAsync(CallWith(body, signature), CancellationToken.None);
        var forged = await harness.Gateway.HandleAsync(CallWith(altered, signature), CancellationToken.None);

        Assert.Equal(200, genuine.Status);
        Assert.Equal(400, forged.Status);
    }

    /// <summary>A delivery whose signature does not match is refused with a plain 400 that says nothing about why.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAForgedSignature()
    {
        var harness = new GatewayHarness();
        var forged = PaddleSigning.Header("not-the-secret", Ts, CompletedEvent);

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent, forged), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("Invalid signature", TextOf(reply));
    }

    /// <summary>A body altered after signing is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesATamperedBody()
    {
        var harness = new GatewayHarness();
        var signature = PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts, CompletedEvent);

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent.Replace("completed", "canceled", StringComparison.Ordinal), signature), CancellationToken.None);

        Assert.Equal(400, reply.Status);
    }

    /// <summary>A genuine signature older than the tolerance is refused, so a captured delivery cannot be replayed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesAStaleSignature()
    {
        var harness = new GatewayHarness();
        var stale = PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts - 3600, CompletedEvent);

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent, stale), CancellationToken.None);

        Assert.Equal(400, reply.Status);
    }

    /// <summary>A request without the signature header is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesARequestWithoutTheSignatureHeader()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent, sendSignature: false), CancellationToken.None);

        Assert.Equal(400, reply.Status);
    }

    /// <summary>With no webhook secret saved nothing can be verified, so every delivery is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesEveryDeliveryWhenNoSecretIsSaved()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.WebhookSecret] = null });

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal("Webhook is not configured", TextOf(reply));
    }

    /// <summary>A call that did not come through the declared callback route gets a problem, never an acknowledgement.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnswersAProblemForACallThatIsNotTheCallbackRoute()
    {
        var harness = new GatewayHarness();

        var wrongArea = await harness.Gateway.HandleAsync(CallWith(CompletedEvent, area: PluginArea.Client), CancellationToken.None);
        var wrongRoute = await harness.Gateway.HandleAsync(CallWith(CompletedEvent, route: "/other"), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Problem, wrongArea.Kind);
        Assert.Equal(PluginReplyKind.Problem, wrongRoute.Kind);
    }
}
