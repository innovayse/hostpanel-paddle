using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>Turns what Paddle says about a transaction into the status the host understands. Every status handed to the host is built here.</summary>
internal static class PaddleTransactionStatusMapper
{
    /// <summary>
    /// Maps a transaction. A paid status is reported as paid only when <see cref="TrustedTotal"/> accepts the answer;
    /// otherwise it is pending, so a payment is never credited without an amount. <c>canceled</c> is declined; every
    /// status that is not finished, and a status Paddle adds later, is pending.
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
                return TrustedTotal(transaction, requestedId, currency) is { } total
                    ? new PaddleStatusReading(
                        new GatewayPaymentStatus(GatewayPaymentState.Paid, transaction.Id, transaction.Status, total, currency.Numeric),
                        PaddlePaymentOutcome.Paid)
                    : Reading(GatewayPaymentState.Pending, transaction.Status, PaddlePaymentOutcome.PaidAnswerUnusable);
            case PaddleTransactionStatus.Canceled:
                return Reading(GatewayPaymentState.Declined, transaction.Status, PaddlePaymentOutcome.Declined);
            case PaddleTransactionStatus.Draft:
            case PaddleTransactionStatus.Ready:
            case PaddleTransactionStatus.Billed:
            case PaddleTransactionStatus.PastDue:
            case PaddleTransactionStatus.Unknown:
            default:
                // Not finished, or a status this plugin does not know: the host keeps waiting and credits nothing.
                return Reading(GatewayPaymentState.Pending, transaction.Status, PaddlePaymentOutcome.Pending);
        }
    }

    /// <summary>Maps a transaction id Paddle does not know: the session is treated as declined, like one that never completed.</summary>
    /// <param name="errorCode">Paddle's error code for the unknown id, kept as the raw status, or <see langword="null"/>.</param>
    /// <returns>The declined status.</returns>
    public static PaddleStatusReading NotFound(string? errorCode)
    {
        return Reading(GatewayPaymentState.Declined, errorCode, PaddlePaymentOutcome.Declined);
    }

    /// <summary>Tells whether Paddle calls a transaction paid, which is what a refund needs.</summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <returns><see langword="true"/> for a paid or completed status.</returns>
    public static bool IsPaidStatus(PaddleTransaction transaction)
    {
        return PaddleWire.Parse(transaction.Status, PaddleTransactionStatus.Unknown)
            is PaddleTransactionStatus.Paid or PaddleTransactionStatus.Completed;
    }

    /// <summary>
    /// Decides whether a paid answer can be trusted as a payment: the transaction id equals the requested one, the currency is
    /// the configured one and the total is a positive whole amount. This is the one place that decides it.
    /// </summary>
    /// <param name="transaction">The transaction Paddle calls paid.</param>
    /// <param name="requestedId">The transaction id the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <returns>The total in minor units when the answer is trusted, otherwise <see langword="null"/>.</returns>
    private static long? TrustedTotal(PaddleTransaction transaction, string requestedId, PaddleCurrency currency)
    {
        var total = PaddleAmounts.ToMinor(transaction.Total);
        var trusted = string.Equals(transaction.Id, requestedId, StringComparison.Ordinal)
            && string.Equals(transaction.CurrencyCode, currency.Alpha, StringComparison.OrdinalIgnoreCase)
            && total is > 0;
        return trusted ? total : null;
    }

    /// <summary>Builds a reading that hands the host no transaction id and no amount.</summary>
    /// <param name="state">The state for the host.</param>
    /// <param name="rawStatus">The raw status for diagnostics.</param>
    /// <param name="outcome">What the transaction meant.</param>
    /// <returns>The reading.</returns>
    private static PaddleStatusReading Reading(GatewayPaymentState state, string? rawStatus, PaddlePaymentOutcome outcome)
    {
        return new PaddleStatusReading(new GatewayPaymentStatus(state, null, rawStatus), outcome);
    }
}
