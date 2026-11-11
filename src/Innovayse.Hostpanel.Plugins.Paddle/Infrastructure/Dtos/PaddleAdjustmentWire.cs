using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>An adjustment as the Adjustments API returns it.</summary>
/// <param name="Id">The adjustment id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The status word, for example <c>pending_approval</c>.</param>
/// <param name="Totals">The adjusted amount.</param>
/// <param name="Reason">The reason recorded on the adjustment.</param>
internal sealed record PaddleAdjustmentWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("totals")] PaddleTotalsWire? Totals = null,
    [property: JsonPropertyName("reason")] string? Reason = null)
{
    /// <summary>Converts the wire adjustment into the plugin's own adjustment.</summary>
    /// <returns>The adjustment.</returns>
    public PaddleAdjustment ToDomain()
    {
        return new PaddleAdjustment(Id, Status, Totals?.Total, Reason);
    }
}
