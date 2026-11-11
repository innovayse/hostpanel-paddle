using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>Turns a Paddle transaction into the status the host understands.</summary>
internal static class PaddleTransactionStatusMapper
{
    /// <summary>
    /// Maps a transaction. A paid status is reported as paid only when the answer is the one asked for and carries what the
    /// host checks: the transaction id equals the requested one, the currency is the configured one and the total is a
    /// positive whole amount. Otherwise it is pending, so a payment is never credited without an amount. <c>canceled</c> is
    /// declined; everything else, including a status Paddle adds later, is pending. This is the one place that decides
    /// whether a paid answer can be trusted.
    /// </summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <param name="requestedId">The transaction id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <returns>The status for the host and what the transaction meant.</returns>
    public static PaddleStatusReading Map(PaddleTransaction transaction, string requestedId, PaddleCurrency currency)
    {
        switch (PaddleWire.Parse(transaction.Status, PaddleTransactionStatus.Unknown))
        {
            case PaddleTransactionStatus.Paid:
            case PaddleTransactionStatus.Completed:
                var total = PaddleAmounts.ToMinor(transaction.Total);
                var trusted = string.Equals(transaction.Id, requestedId, StringComparison.Ordinal)
                    && string.Equals(transaction.CurrencyCode, currency.Alpha, StringComparison.OrdinalIgnoreCase)
                    && total is > 0;
                return trusted
                    ? new PaddleStatusReading(
                        new GatewayPaymentStatus(GatewayPaymentState.Paid, transaction.Id, transaction.Status, total, currency.Numeric),
                        PaddlePaymentOutcome.Paid)
                    : new PaddleStatusReading(
                        new GatewayPaymentStatus(GatewayPaymentState.Pending, null, transaction.Status),
                        PaddlePaymentOutcome.PaidAnswerUnusable);
            case PaddleTransactionStatus.Canceled:
                return new PaddleStatusReading(
                    new GatewayPaymentStatus(GatewayPaymentState.Declined, null, transaction.Status), PaddlePaymentOutcome.Declined);
            default:
                return new PaddleStatusReading(
                    new GatewayPaymentStatus(GatewayPaymentState.Pending, null, transaction.Status), PaddlePaymentOutcome.Pending);
        }
    }

    /// <summary>Tells whether Paddle calls a transaction paid, which is what a refund needs.</summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <returns><see langword="true"/> for a paid or completed status.</returns>
    public static bool IsPaidStatus(PaddleTransaction transaction)
    {
        return PaddleWire.Parse(transaction.Status, PaddleTransactionStatus.Unknown)
            is PaddleTransactionStatus.Paid or PaddleTransactionStatus.Completed;
    }
}
