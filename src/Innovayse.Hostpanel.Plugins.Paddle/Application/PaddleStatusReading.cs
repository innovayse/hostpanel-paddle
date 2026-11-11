using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>A transaction read from Paddle: the status the host gets, and why.</summary>
/// <param name="Status">The status handed to the host.</param>
/// <param name="Outcome">What the transaction meant, so the caller can tell a trusted payment from a paid answer that was kept pending.</param>
internal sealed record PaddleStatusReading(GatewayPaymentStatus Status, PaddlePaymentOutcome Outcome);
