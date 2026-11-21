using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Paddle.Application;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>
/// Paddle's notifications: a delivery signed by the destination's secret only ever makes the plugin ask the host to
/// read that transaction again, and a delivery that is not signed is refused.
/// </summary>
public sealed class PaddleWebhookEndpointTests
{
    /// <summary>The moment the tests treat as now.</summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Builds the call a notification becomes.</summary>
    /// <param name="body">The posted JSON.</param>
    /// <param name="signature">The <c>Paddle-Signature</c> header value, or <see langword="null"/> for none.</param>
    /// <param name="host">The host API bound to the call.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(string body, string? signature, IPluginHostApi host)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (signature is not null)
        {
            headers["paddle-signature"] = [signature];
        }

        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new FakePluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }

    /// <summary>Builds a call whose signature is valid for the body now.</summary>
    /// <param name="body">The posted JSON.</param>
    /// <param name="host">The host API bound to the call.</param>
    /// <returns>The call.</returns>
    private static PluginCall SignedCall(string body, IPluginHostApi host)
    {
        return Call(body, PaddleSignatures.Header(body, Now), host);
    }

    /// <summary>Builds the endpoint under test with the test secret on a clock fixed at <see cref="Now"/>.</summary>
    /// <param name="logger">The logger the endpoint writes to.</param>
    /// <param name="secret">The configured secret.</param>
    /// <returns>The endpoint.</returns>
    private static PaddleWebhookEndpoint Endpoint(ILogger logger, string? secret = PaddleSignatures.Secret)
    {
        return new PaddleWebhookEndpoint(secret, new PaddleEventReader(), new FakeTimeProvider(Now), logger);
    }

    /// <summary>Checks the answer is an empty reply with the given status.</summary>
    /// <param name="reply">The reply.</param>
    /// <param name="status">The expected HTTP status.</param>
    private static void AssertEmpty(PluginReply reply, int status)
    {
        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal(status, reply.Status);
        Assert.True(reply.RawBody.IsEmpty);
    }

    /// <summary>
    /// A signed transaction event makes the plugin ask the host to read that transaction, and nothing else
    /// happens.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("transaction.completed")]
    [InlineData("transaction.paid")]
    [InlineData("transaction.payment_failed")]
    [InlineData("transaction.canceled")]
    public async Task HandleAsync_SignedTransactionEvent_RequestsOneRead(string eventType)
    {
        var host = new RecordingPaymentHostApi();
        var logger = new CapturingLogger<PaddleWebhookEndpoint>();

        var body = PaddleSamples.Notification(eventType, PaddleSamples.TransactionId);

        var reply = await Endpoint(logger).HandleAsync(SignedCall(body, host), CancellationToken.None);

        AssertEmpty(reply, 200);
        Assert.Equal(new[] { PaddleSamples.TransactionId }, host.Requested.ToArray());
        Assert.Empty(logger.Entries);
    }

    /// <summary>
    /// An adjustment event reads the transaction of the adjustment, and a rejected refund is logged as a warning.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RejectedAdjustment_RequestsTheReadAndLogsAWarning()
    {
        var host = new RecordingPaymentHostApi();
        var logger = new CapturingLogger<PaddleWebhookEndpoint>();

        var reply = await Endpoint(logger).HandleAsync(
            SignedCall(PaddleSamples.AdjustmentNotification("rejected"), host), CancellationToken.None);

        AssertEmpty(reply, 200);
        Assert.Equal(new[] { PaddleSamples.TransactionId }, host.Requested.ToArray());
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains(PaddleSamples.TransactionId, entry.Message);
    }

    /// <summary>An adjustment that is approved is read but not warned about.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_ApprovedAdjustment_RequestsTheReadWithoutAWarning()
    {
        var host = new RecordingPaymentHostApi();
        var logger = new CapturingLogger<PaddleWebhookEndpoint>();

        await Endpoint(logger).HandleAsync(
            SignedCall(PaddleSamples.AdjustmentNotification("approved"), host), CancellationToken.None);

        Assert.Equal(new[] { PaddleSamples.TransactionId }, host.Requested.ToArray());
        Assert.Empty(logger.Entries);
    }

    /// <summary>
    /// A signed event the plugin does not act on, or a body without a transaction id, requests nothing and is
    /// still answered with a 200.
    /// </summary>
    /// <param name="body">The posted JSON.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"event_type\":\"subscription.created\",\"data\":{\"id\":\"sub_01h8bxpvx398a7zbawb5f2z0td\"}}")]
    [InlineData("{\"event_type\":\"transaction.completed\",\"data\":{\"id\":\"not-an-id\"}}")]
    [InlineData("not json")]
    public async Task HandleAsync_SignedEventWithNothingToRead_RequestsNothing(string body)
    {
        var host = new RecordingPaymentHostApi();

        var reply = await Endpoint(new CapturingLogger<PaddleWebhookEndpoint>()).HandleAsync(
            SignedCall(body, host), CancellationToken.None);

        AssertEmpty(reply, 200);
        Assert.Empty(host.Requested);
    }

    /// <summary>
    /// A delivery that is missing, wrongly or stalely signed is refused with a 400 and requests nothing.
    /// </summary>
    /// <param name="fault">Which fault the delivery has.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(DeliveryFault.Missing)]
    [InlineData(DeliveryFault.Wrong)]
    [InlineData(DeliveryFault.Stale)]
    public async Task HandleAsync_UnsignedDelivery_IsRefused(DeliveryFault fault)
    {
        var body = PaddleSamples.Notification("transaction.completed", PaddleSamples.TransactionId);
        var signature = fault switch
        {
            DeliveryFault.Wrong => PaddleSignatures.Header(body, Now, "another-secret"),
            DeliveryFault.Stale => PaddleSignatures.Header(body, Now.AddMinutes(-6)),
            _ => null,
        };
        var host = new RecordingPaymentHostApi();

        var reply = await Endpoint(new CapturingLogger<PaddleWebhookEndpoint>()).HandleAsync(
            Call(body, signature, host), CancellationToken.None);

        AssertEmpty(reply, 400);
        Assert.Empty(host.Requested);
    }

    /// <summary>Without a configured secret every delivery is refused, even one signed with the empty key.</summary>
    /// <param name="secret">The configured secret.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task HandleAsync_NoSecretConfigured_RefusesEveryDelivery(string? secret)
    {
        var body = PaddleSamples.Notification("transaction.completed", PaddleSamples.TransactionId);
        var host = new RecordingPaymentHostApi();

        var reply = await Endpoint(new CapturingLogger<PaddleWebhookEndpoint>(), secret).HandleAsync(
            Call(body, PaddleSignatures.Header(body, Now, secret ?? string.Empty), host), CancellationToken.None);

        AssertEmpty(reply, 400);
        Assert.Empty(host.Requested);
    }

    /// <summary>
    /// A host without the payment capability cannot take a read request, so the signed call is answered.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutThePaymentCapability_IsAnsweredWithoutARead()
    {
        var body = PaddleSamples.Notification("transaction.completed", PaddleSamples.TransactionId);

        var reply = await Endpoint(new CapturingLogger<PaddleWebhookEndpoint>()).HandleAsync(
            SignedCall(body, new PlainHostApi()), CancellationToken.None);

        AssertEmpty(reply, 200);
    }

    /// <summary>
    /// The gateway the host loads answers the notification through the same endpoint, with its own secret setting
    /// and clock, and calls nobody.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Gateway_HandleAsync_DelegatesToTheEndpoint()
    {
        var host = new RecordingPaymentHostApi();
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaddleConfigKeys.WebhookSecret] = PaddleSignatures.Secret });
        var body = PaddleSamples.Notification("transaction.completed", PaddleSamples.TransactionId);

        var reply = await harness.Gateway.HandleAsync(
            Call(body, PaddleSignatures.Header(body, harness.Time.GetUtcNow()), host), CancellationToken.None);

        AssertEmpty(reply, 200);
        Assert.Equal(new[] { PaddleSamples.TransactionId }, host.Requested.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The gateway without a secret setting refuses the delivery.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Gateway_HandleAsync_WithoutASecretSetting_Refuses()
    {
        var harness = new GatewayHarness();
        var body = PaddleSamples.Notification("transaction.completed", PaddleSamples.TransactionId);

        var reply = await harness.Gateway.HandleAsync(
            Call(body, PaddleSignatures.Header(body, harness.Time.GetUtcNow()), new RecordingPaymentHostApi()),
            CancellationToken.None);

        AssertEmpty(reply, 400);
    }

    /// <summary>A missing call is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NullCall_IsRefused()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => Endpoint(new CapturingLogger<PaddleWebhookEndpoint>()).HandleAsync(null!, CancellationToken.None));
    }
}
