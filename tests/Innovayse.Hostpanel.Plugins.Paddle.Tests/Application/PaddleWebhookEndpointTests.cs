using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>
/// The webhook as the host delivers it: a callback call with the raw body and the headers, answered with a plain
/// acknowledgement. A delivery with a valid, fresh signature is accepted and recorded once, a forged or stale one is
/// refused, a redelivery is a no-op, and an event the plugin does not act on is acknowledged so Paddle stops sending it.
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
    /// <param name="body">The raw body.</param>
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
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }

    /// <summary>Reads the text of a raw reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>A genuine delivery is accepted with a plain 200 and recorded once under its event id with the state it implies; no call is made to Paddle.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AcceptsAGenuineDelivery()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(200, reply.Status);
        Assert.StartsWith("text/plain", reply.ContentType, StringComparison.Ordinal);
        Assert.Equal("OK", TextOf(reply));
        Assert.Equal($"transaction.completed;Paid;{PaddleSamples.TransactionId}", _store.Values["paddle:event:evt_01h8"]);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A delivery whose signature does not match is refused with a plain 400 that says nothing about why, and nothing is recorded.</summary>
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
        Assert.Equal(0, _store.Writes);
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
        Assert.Equal(0, _store.Writes);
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
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A request without the signature header is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RefusesARequestWithoutTheSignatureHeader()
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(CompletedEvent, sendSignature: false), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>The same event delivered twice is acknowledged both times but recorded once.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AcknowledgesARedeliveryWithoutRecordingItAgain()
    {
        var harness = new GatewayHarness();

        var first = await harness.Gateway.HandleAsync(CallWith(CompletedEvent), CancellationToken.None);
        var second = await harness.Gateway.HandleAsync(CallWith(CompletedEvent), CancellationToken.None);

        Assert.Equal(200, first.Status);
        Assert.Equal(200, second.Status);
        Assert.Equal("OK", TextOf(second));
        Assert.Equal(1, _store.Writes);
    }

    /// <summary>A refund event is recorded with no payment state and the transaction it belongs to.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RecordsAnAdjustmentEventWithTheTransaction()
    {
        var harness = new GatewayHarness();
        var body = $$$"""{"event_id":"evt_adj","event_type":"adjustment.updated","data":{"id":"adj_1","transaction_id":"{{{PaddleSamples.TransactionId}}}","status":"approved"}}""";

        var reply = await harness.Gateway.HandleAsync(CallWith(body), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal($"adjustment.updated;;{PaddleSamples.TransactionId}", _store.Values["paddle:event:evt_adj"]);
    }

    /// <summary>An event type the plugin does not act on is acknowledged with 200, so Paddle does not retry it, and is not recorded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AcknowledgesAnUnknownEventType()
    {
        var harness = new GatewayHarness();
        const string body = """{"event_id":"evt_9","event_type":"customer.created","data":{"id":"ctm_1"}}""";

        var reply = await harness.Gateway.HandleAsync(CallWith(body), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal("OK", TextOf(reply));
        Assert.Equal(0, _store.Writes);
    }

    /// <summary>A verified body that is not an event, or whose event id is not safe as a store key, is acknowledged and dropped.</summary>
    /// <param name="body">The signed body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("""{"hello":"world"}""")]
    [InlineData("not json")]
    [InlineData("""{"event_id":"evt 1/../x","event_type":"transaction.paid","data":{"id":"txn_1"}}""")]
    public async Task HandleAsync_AcknowledgesAVerifiedBodyItCannotUse(string body)
    {
        var harness = new GatewayHarness();

        var reply = await harness.Gateway.HandleAsync(CallWith(body), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(0, _store.Writes);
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
        Assert.Equal(0, _store.Writes);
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
