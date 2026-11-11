using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Webhooks;

/// <summary>Reads the fields this plugin needs out of a webhook event body.</summary>
internal static class PaddleWebhookEventParser
{
    /// <summary>
    /// Parses an event body. Only call this for a delivery whose signature was verified.
    /// </summary>
    /// <param name="body">The raw event body.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not JSON or has no event type.</returns>
    public static PaddleWebhookEvent? Parse(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Text(root, "event_type") is not { Length: > 0 } eventType)
            {
                return null;
            }

            var data = root.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object ? d : (JsonElement?)null;
            var orderId = data is { } payload
                ? Text(payload, PaddleWebhookEventTypes.IsAdjustment(eventType) ? "transaction_id" : "id")
                : null;
            return new PaddleWebhookEvent(Text(root, "event_id"), eventType, orderId, StateOf(eventType));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Maps an event type to the payment state it implies. An adjustment implies none: money moved back, and declined
    /// would tell the host the payment never happened.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <returns>The state, or <see langword="null"/> for a type that implies none.</returns>
    private static GatewayPaymentState? StateOf(string eventType)
    {
        return eventType switch
        {
            PaddleWebhookEventTypes.TransactionPaid or PaddleWebhookEventTypes.TransactionCompleted => GatewayPaymentState.Paid,
            PaddleWebhookEventTypes.TransactionPastDue or PaddleWebhookEventTypes.TransactionPaymentFailed => GatewayPaymentState.Pending,
            PaddleWebhookEventTypes.TransactionCanceled => GatewayPaymentState.Declined,
            _ => null,
        };
    }

    /// <summary>Reads a string member of an object.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or not a string.</returns>
    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
