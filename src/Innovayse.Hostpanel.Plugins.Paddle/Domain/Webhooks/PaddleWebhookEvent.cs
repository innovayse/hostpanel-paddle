using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;

/// <summary>What this plugin reads from a verified webhook event.</summary>
/// <param name="Id">The Paddle event id; the same event is delivered again until it is acknowledged, so a consumer deduplicates by it.</param>
/// <param name="EventType">The event type, for example <see cref="PaddleWebhookEventTypes.TransactionCompleted"/>.</param>
/// <param name="GatewayOrderId">The Paddle transaction id the event is about, which is the host's gateway order id; <see langword="null"/> when the event does not carry it.</param>
/// <param name="State">The payment state the event implies, or <see langword="null"/> for an event type that implies none.</param>
public sealed record PaddleWebhookEvent(
    string? Id,
    string EventType,
    string? GatewayOrderId,
    GatewayPaymentState? State);
