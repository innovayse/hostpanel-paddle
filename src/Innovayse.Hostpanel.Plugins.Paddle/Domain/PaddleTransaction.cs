using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>A transaction as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The Paddle transaction id; the gateway order id of this plugin.</param>
/// <param name="Status">The status word exactly as Paddle wrote it, for example <c>completed</c>.</param>
/// <param name="CurrencyCode">The alphabetic ISO 4217 currency code of the transaction, when Paddle stated it.</param>
/// <param name="Total">The amount the payer owes, as Paddle's text of the currency's lowest denomination, when Paddle stated it.</param>
/// <param name="CheckoutUrl">The page the payer is sent to, or <see langword="null"/> when Paddle named none.</param>
/// <param name="LineItemId">The id of the transaction's one line item, which a refund is made against; <see langword="null"/> when Paddle named none.</param>
internal sealed record PaddleTransaction(
    string? Id,
    string? Status,
    string? CurrencyCode,
    string? Total,
    string? CheckoutUrl,
    string? LineItemId)
{
    /// <summary>Gets <see cref="Status"/> read as one of the statuses this plugin acts on; <see cref="PaddleTransactionStatus.Unknown"/> for any other word.</summary>
    public PaddleTransactionStatus StatusKind => PaddleWire.Parse(Status, PaddleTransactionStatus.Unknown);
}
