using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The <c>checkout</c> member of a transaction.</summary>
/// <param name="Url">The address of the page where the payer pays.</param>
internal sealed record PaddleCheckoutWire(
    [property: JsonPropertyName("url")] string? Url);
