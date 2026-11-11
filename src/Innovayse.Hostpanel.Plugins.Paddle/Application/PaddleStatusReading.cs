using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>A transaction read from Paddle: the status the host gets, and whether a paid answer had to be kept pending.</summary>
/// <param name="Status">The status handed to the host.</param>
/// <param name="PaidAnswerUnusable"><see langword="true"/> when Paddle calls the payment paid but the answer is not the one asked for or carries no usable amount, so it was not trusted and the status is pending.</param>
internal sealed record PaddleStatusReading(GatewayPaymentStatus Status, bool PaidAnswerUnusable = false);
