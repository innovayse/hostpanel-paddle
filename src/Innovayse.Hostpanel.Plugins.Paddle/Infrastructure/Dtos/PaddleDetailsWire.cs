using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The <c>details</c> member of a transaction.</summary>
/// <param name="Totals">The totals of the transaction.</param>
/// <param name="LineItems">The line items; this plugin creates exactly one.</param>
internal sealed record PaddleDetailsWire(
    [property: JsonPropertyName("totals")] PaddleTotalsWire? Totals,
    [property: JsonPropertyName("line_items")] IReadOnlyList<PaddleLineItemWire>? LineItems);
