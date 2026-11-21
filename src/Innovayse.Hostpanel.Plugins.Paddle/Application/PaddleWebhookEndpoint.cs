using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>
/// Answers Paddle's notifications. A notification is accepted only when its <c>Paddle-Signature</c> verifies against
/// the secret of the notification destination, and even then it decides nothing: it names a transaction, and the
/// endpoint asks the host to read that transaction again through the plugin's own status read, which asks Paddle with
/// the API key. A replayed or repeated delivery therefore costs one extra read and credits nothing.
/// </summary>
internal sealed class PaddleWebhookEndpoint : IPluginEndpoints
{
    /// <summary>The media type of the empty answer.</summary>
    private const string TextContentType = "text/plain; charset=utf-8";

    /// <summary>The HTTP status Paddle wants for a delivery it may stop retrying.</summary>
    private const int OkStatus = 200;

    /// <summary>The HTTP status for a delivery that is not signed by the configured secret.</summary>
    private const int RefusedStatus = 400;

    /// <summary>The secret key of the notification destination; blank when none is configured.</summary>
    private readonly string? _secret;

    /// <summary>Reads the body of a notification whose signature verified.</summary>
    private readonly IPaddleEventReader _reader;

    /// <summary>The clock the signature timestamp is compared with.</summary>
    private readonly TimeProvider _time;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="secret">The secret key of the notification destination; blank refuses every delivery.</param>
    /// <param name="reader">Reads the body of a notification whose signature verified.</param>
    /// <param name="time">The clock the signature timestamp is compared with.</param>
    /// <param name="logger">Structured logger.</param>
    public PaddleWebhookEndpoint(string? secret, IPaddleEventReader reader, TimeProvider time, ILogger logger)
    {
        _secret = secret;
        _reader = reader;
        _time = time;
        _logger = logger;
    }

    /// <summary>Handles one notification.</summary>
    /// <param name="call">The matched callback call; its body is the JSON Paddle posted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// An empty <c>400</c> when the signature is missing, stale, wrong or no secret is configured, otherwise an empty
    /// <c>200</c> whatever the event was, so an event this plugin does not act on never makes Paddle retry.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> is <see langword="null"/>.</exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!PaddleWebhookSignature.IsValid(SignatureOf(call), call.Body.Span, _secret, _time.GetUtcNow()))
        {
            return Reply(RefusedStatus);
        }

        if (_reader.Read(call.Body) is { } received)
        {
            if (received.AdjustmentStatus == PaddleAdjustmentStatus.Rejected)
            {
                // The host has no state for a refund that Paddle rejects after accepting it, so the only trace is here.
                _logger.LogWarning("Paddle rejected a refund of transaction {TransactionId}", received.OrderId);
            }

            if (call.Host is IPluginHostPaymentApi host)
            {
                await host.RequestOrderReadAsync(received.OrderId, ct);
            }
        }

        return Reply(OkStatus);
    }

    /// <summary>Finds the signature header of a call.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The header value, or <see langword="null"/> when the call carries none.</returns>
    private static string? SignatureOf(PluginCall call)
    {
        foreach (var (name, values) in call.Headers)
        {
            if (string.Equals(name, PaddleWebhookSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            {
                return values.FirstOrDefault();
            }
        }

        return null;
    }

    /// <summary>Builds an empty reply.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Reply(int status)
    {
        return PluginReply.Raw(status, ReadOnlyMemory<byte>.Empty, TextContentType);
    }
}
