using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>A transaction as the Transactions API returns it (create and get).</summary>
/// <param name="Id">The transaction id; the gateway order id of this plugin.</param>
/// <param name="Status">The status word, for example <c>completed</c>.</param>
/// <param name="CurrencyCode">The alphabetic currency code.</param>
/// <param name="Details">The totals and line items.</param>
/// <param name="Checkout">The checkout address.</param>
/// <param name="Payments">The payment attempts, each with its status and, when it failed, its error code.</param>
internal sealed record PaddleTransactionWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("currency_code")] string? CurrencyCode = null,
    [property: JsonPropertyName("details")] PaddleDetailsWire? Details = null,
    [property: JsonPropertyName("checkout")] PaddleCheckoutWire? Checkout = null,
    [property: JsonPropertyName("payments")] IReadOnlyList<PaddlePaymentWire>? Payments = null)
{
    /// <summary>Converts the wire transaction into the plugin's own transaction.</summary>
    /// <returns>The transaction.</returns>
    public PaddleTransaction ToDomain()
    {
        return new PaddleTransaction(
            Id,
            Status,
            Details?.Totals?.CurrencyCode ?? CurrencyCode,
            Details?.Totals?.Total,
            Checkout?.Url,
            Details?.LineItems?.FirstOrDefault()?.Id,
            Payments?.Select(p => p.ToDomain()).ToList());
    }
}
