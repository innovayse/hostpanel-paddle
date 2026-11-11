namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>An adjustment (a refund) as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The adjustment id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The status word exactly as Paddle wrote it, for example <c>pending_approval</c>.</param>
/// <param name="Total">The adjusted amount, as Paddle's text of the currency's lowest denomination, when Paddle stated it.</param>
/// <param name="Reason">The reason recorded on the adjustment, which carries the host's refund id for a refund this plugin made.</param>
internal sealed record PaddleAdjustment(string? Id, string? Status, string? Total, string? Reason);
