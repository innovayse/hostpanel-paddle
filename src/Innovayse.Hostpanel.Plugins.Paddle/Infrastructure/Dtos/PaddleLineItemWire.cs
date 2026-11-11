using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>One line item of a transaction.</summary>
/// <param name="Id">The line item id, the reference a refund is made against.</param>
internal sealed record PaddleLineItemWire(
    [property: JsonPropertyName("id")] string? Id);
