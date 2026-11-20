using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>A customer as the Customers API returns it; only the id is used.</summary>
/// <param name="Id">The customer id, which starts with <c>ctm_</c>.</param>
internal sealed record PaddleCustomerWire(
    [property: JsonPropertyName("id")] string? Id);
