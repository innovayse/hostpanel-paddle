using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;

/// <summary>The calls this plugin makes to Paddle. The application layer depends on this port, never on the HTTP client behind it.</summary>
internal interface IPaddleApi
{
    /// <summary>Creates a transaction for one amount that is not in the product catalog. Paddle answers with the transaction id and the checkout address.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="taxCategory">The tax category of the product created for the transaction.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created transaction.</returns>
    Task<PaddleTransaction> CreateTransactionAsync(
        PaymentInstruction instruction, PaddleCurrency currency, PaddleTaxCategory taxCategory, CancellationToken ct);

    /// <summary>Reads a transaction.</summary>
    /// <param name="transactionId">The Paddle transaction id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction.</returns>
    Task<PaddleTransaction> GetTransactionAsync(string transactionId, CancellationToken ct);

    /// <summary>Lists the refund adjustments of a transaction, oldest first.</summary>
    /// <param name="transactionId">The Paddle transaction id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The adjustments; empty when the transaction was never refunded.</returns>
    Task<IReadOnlyList<PaddleAdjustment>> ListRefundsAsync(string transactionId, CancellationToken ct);

    /// <summary>Refunds part of a transaction's line item.</summary>
    /// <param name="transactionId">The Paddle transaction id.</param>
    /// <param name="lineItemId">The id of the transaction's line item.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="reason">The reason to record on the adjustment, which carries the host refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The adjustment Paddle created.</returns>
    Task<PaddleAdjustment> CreateRefundAsync(string transactionId, string lineItemId, long amountMinor, string reason, CancellationToken ct);
}
