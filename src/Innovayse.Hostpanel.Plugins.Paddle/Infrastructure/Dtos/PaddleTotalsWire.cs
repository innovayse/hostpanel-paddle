using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The totals of a transaction or of an adjustment.</summary>
/// <param name="Total">The total as text of the currency's lowest denomination.</param>
/// <param name="CurrencyCode">The alphabetic currency code.</param>
internal sealed record PaddleTotalsWire(
    [property: JsonPropertyName("total")] string? Total,
    [property: JsonPropertyName("currency_code")] string? CurrencyCode);
