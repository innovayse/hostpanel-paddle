using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// What the plugin takes from a Paddle notification: which event it was and which transaction it concerns.
/// </summary>
/// <param name="Type">The event.</param>
/// <param name="OrderId">The id of the transaction the event concerns, which is the gateway order id.</param>
/// <param name="AdjustmentStatus">The status of the adjustment for an adjustment event, otherwise
/// <see langword="null"/>.</param>
internal sealed record PaddleWebhookEvent(
    PaddleEventType Type, string OrderId, PaddleAdjustmentStatus? AdjustmentStatus);
