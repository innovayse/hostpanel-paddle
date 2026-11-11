using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>Turns a Paddle transaction into the status the host understands.</summary>
internal static class PaddleTransactionStatusMapper
{
    /// <summary>
    /// Maps a transaction. Only <c>paid</c> and <c>completed</c> are paid; <c>canceled</c> is declined; everything else,
    /// including a status Paddle adds later, is pending, so an unknown word can never count as success.
    /// </summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <returns>The mapped status, with the transaction id as transaction id and the amount and currency when paid.</returns>
    public static GatewayPaymentStatus Map(PaddleTransaction transaction)
    {
        switch (PaddleWire.Parse(transaction.Status, PaddleTransactionStatus.Unknown))
        {
            case PaddleTransactionStatus.Paid:
            case PaddleTransactionStatus.Completed:
                var currency = PaddleCurrencies.FromAlpha(transaction.CurrencyCode);
                return new GatewayPaymentStatus(
                    GatewayPaymentState.Paid,
                    transaction.Id,
                    transaction.Status,
                    currency is null ? null : PaddleAmounts.ToMinor(transaction.Total),
                    currency?.Numeric);
            case PaddleTransactionStatus.Canceled:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, transaction.Status);
            default:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, transaction.Status);
        }
    }

    /// <summary>Tells whether a transaction holds money that a refund can be made against.</summary>
    /// <param name="transaction">The transaction as Paddle reports it.</param>
    /// <returns><see langword="true"/> for a paid or completed transaction.</returns>
    public static bool IsRefundable(PaddleTransaction transaction)
    {
        return PaddleWire.Parse(transaction.Status, PaddleTransactionStatus.Unknown)
            is PaddleTransactionStatus.Paid or PaddleTransactionStatus.Completed;
    }
}
