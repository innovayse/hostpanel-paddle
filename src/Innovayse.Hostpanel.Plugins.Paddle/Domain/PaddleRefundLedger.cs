using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// Reads the refunds Paddle already holds for a transaction. Paddle has no idempotency key for an adjustment, so a retried
/// refund is recognised by the total Paddle reports: when it already covers what the host recorded plus this refund, the
/// refund happened and must not be made again.
/// </summary>
internal static class PaddleRefundLedger
{
    /// <summary>Tells whether an adjustment still stands as a refund: waiting for approval or approved. A rejected or reversed one moved no money.</summary>
    /// <param name="adjustment">The adjustment.</param>
    /// <returns><see langword="true"/> when its money goes or went back to the payer.</returns>
    public static bool Counts(PaddleAdjustment adjustment)
    {
        return PaddleWire.Parse(adjustment.Status, PaddleAdjustmentStatus.Unknown)
            is PaddleAdjustmentStatus.PendingApproval or PaddleAdjustmentStatus.Approved;
    }

    /// <summary>Finds the earlier refund a repeated request stands for.</summary>
    /// <param name="adjustments">Every refund adjustment of the transaction, oldest first.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund, in minor units.</param>
    /// <param name="amountMinor">The amount of this refund, in minor units.</param>
    /// <returns>
    /// The newest standing adjustment when the standing total is at least <paramref name="alreadyRefundedMinor"/> plus
    /// <paramref name="amountMinor"/>, which means this refund was made already; otherwise <see langword="null"/>.
    /// </returns>
    public static PaddleAdjustment? FindEarlier(IReadOnlyList<PaddleAdjustment> adjustments, long alreadyRefundedMinor, long amountMinor)
    {
        var standing = adjustments.Where(Counts).ToList();
        var total = standing.Sum(a => PaddleAmounts.ToMinor(a.Total) ?? 0);
        return total >= alreadyRefundedMinor + amountMinor ? standing.LastOrDefault() : null;
    }
}
