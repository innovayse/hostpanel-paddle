using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>One entry of a transaction's <c>payments</c> array. Only the members this plugin reads are bound.</summary>
/// <param name="Status">The attempt's status word.</param>
/// <param name="ErrorCode">Why the attempt failed; null when it was captured.</param>
/// <param name="CreatedAt">When the attempt was made.</param>
internal sealed record PaddlePaymentWire(
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("error_code")] string? ErrorCode = null,
    [property: JsonPropertyName("created_at")] DateTimeOffset? CreatedAt = null)
{
    /// <summary>Converts the wire attempt into the plugin's own attempt.</summary>
    /// <returns>The attempt.</returns>
    public PaddlePaymentAttempt ToDomain() => new(Status, ErrorCode, CreatedAt);
}
