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
    /// status that is not finished, and a status Paddle adds later, is pending. <c>past_due</c> is pending as well: no money
    /// was taken and Paddle may still collect it, so it is neither paid nor final. A declined or pending answer carries the
    /// reason of the latest failed payment attempt, mapped to the host's own <see cref="PaymentFailureReason"/>.
    /// </summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <param name="requestedId">The transaction id the host asked about.</param>
    /// <returns>The status for the host, and whether a paid answer was kept pending.</returns>
    public static PaddleStatusReading Map(PaddleTransaction transaction, string requestedId)
    {
        switch (transaction.StatusKind)
        {
            case PaddleTransactionStatus.Paid:
            case PaddleTransactionStatus.Completed:
                return TrustedTotal(transaction, requestedId) is { } trusted
                    ? new PaddleStatusReading(
                        new GatewayPaymentStatus(GatewayPaymentState.Paid, transaction.Id, transaction.Status, trusted.Total, trusted.Currency.Numeric))
                    : new PaddleStatusReading(Status(GatewayPaymentState.Pending, transaction.Status), PaidAnswerUnusable: true);
            case PaddleTransactionStatus.Canceled:
                return new PaddleStatusReading(Status(GatewayPaymentState.Declined, transaction.Status, FailureReason(transaction)));
            default:
                // Draft, ready, billed, past_due and every other status, known or added later: not finished, so the host keeps
                // waiting and credits nothing. A failed attempt on it is reported so the payer knows why and can retry.
                return new PaddleStatusReading(Status(GatewayPaymentState.Pending, transaction.Status, FailureReason(transaction)));
        }
    }

    /// <summary>Maps a transaction id Paddle does not know: the session is treated as declined, like one that never completed.</summary>
    /// <param name="errorCode">Paddle's error code for the unknown id, kept as the raw status, or <see langword="null"/>.</param>
    /// <returns>The declined status.</returns>
    public static PaddleStatusReading NotFound(string? errorCode)
    {
        return new PaddleStatusReading(Status(GatewayPaymentState.Declined, errorCode));
    }

    /// <summary>Tells whether Paddle calls a transaction paid, which is what a refund needs.</summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <returns><see langword="true"/> for a paid or completed status.</returns>
    public static bool IsPaidStatus(PaddleTransaction transaction)
    {
        return transaction.StatusKind is PaddleTransactionStatus.Paid or PaddleTransactionStatus.Completed;
    }

    /// <summary>
    /// Decides whether a paid answer can be trusted as a payment: the transaction id equals the requested one, the
    /// transaction's own <c>currency_code</c> is one this plugin charges in and the total is a positive whole amount. The
    /// currency reported is the transaction's own, never a setting, so the host compares what Paddle actually charged with
    /// the invoice and refuses any other currency. This is the one place that decides it.
    /// </summary>
    /// <param name="transaction">The transaction Paddle calls paid.</param>
    /// <param name="requestedId">The transaction id the host asked about.</param>
    /// <returns>The total in minor units and the currency when the answer is trusted, otherwise <see langword="null"/>.</returns>
    private static (long Total, PaddleCurrency Currency)? TrustedTotal(PaddleTransaction transaction, string requestedId)
    {
        var total = PaddleAmounts.ToMinor(transaction.Total);
        var currency = PaddleCurrencies.FromAlpha(transaction.CurrencyCode);
        var trusted = string.Equals(transaction.Id, requestedId, StringComparison.Ordinal)
            && currency is not null
            && total is > 0;
        return trusted ? (total!.Value, currency!) : null;
    }

    /// <summary>The reason of the latest payment attempt when it failed with an error code; otherwise <see langword="null"/>.</summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <returns>The reason for the host, or <see langword="null"/>.</returns>
    private static PaymentFailureReason? FailureReason(PaddleTransaction transaction)
    {
        return transaction.LatestPayment?.ErrorKind is { } code ? PaddleFailureReasons.From(code) : null;
    }

    /// <summary>Builds a status that hands the host no transaction id and no amount.</summary>
    /// <param name="state">The state for the host.</param>
    /// <param name="rawStatus">The raw status for diagnostics.</param>
    /// <param name="reason">Why the latest attempt failed, or <see langword="null"/>.</param>
    /// <returns>The status.</returns>
    private static GatewayPaymentStatus Status(GatewayPaymentState state, string? rawStatus, PaymentFailureReason? reason = null)
    {
        return new GatewayPaymentStatus(state, null, rawStatus) { FailureReason = reason };
    }
}
