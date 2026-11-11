using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// Reads the refunds Paddle already holds for a transaction. Paddle has no idempotency key for an adjustment, so the host's
/// refund id is written into the adjustment's reason and a retry finds its own adjustment by it. Only when no adjustment
/// carries the id does the total Paddle reports decide, the way the SDK describes for gateways without a key.
/// </summary>
internal static class PaddleRefundLedger
{
    /// <summary>The text before the refund id in the reason; Paddle requires a reason and may show it to the payer.</summary>
    private const string ReasonPrefix = "Refund issued by the merchant, reference ";

    /// <summary>Writes the reason of a refund, which names the host's refund id.</summary>
    /// <param name="refundId">The host's stable refund id.</param>
    /// <returns>The reason text.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is null, empty or white space.</exception>
    public static string ReasonFor(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return ReasonPrefix + refundId;
    }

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
    /// <param name="refundId">The host's stable refund id of this refund.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund, in minor units.</param>
    /// <param name="amountMinor">The amount of this refund, in minor units.</param>
    /// <returns>
    /// The standing adjustment whose reason names <paramref name="refundId"/>. When there is none, the newest standing
    /// adjustment if the standing total is at least <paramref name="alreadyRefundedMinor"/> plus
    /// <paramref name="amountMinor"/>: that fallback also covers a refund made before the id was written, but it cannot tell
    /// this refund from one made outside the plugin, so the id always wins. Otherwise <see langword="null"/>.
    /// </returns>
    public static PaddleAdjustment? FindEarlier(
        IReadOnlyList<PaddleAdjustment> adjustments, string refundId, long alreadyRefundedMinor, long amountMinor)
    {
        var standing = adjustments.Where(Counts).ToList();
        var reason = ReasonFor(refundId);
        var byId = standing.LastOrDefault(a => string.Equals(a.Reason, reason, StringComparison.Ordinal));
        if (byId is not null)
        {
            return byId;
        }

        var total = standing.Sum(a => PaddleAmounts.ToMinor(a.Total) ?? 0);
        return total >= alreadyRefundedMinor + amountMinor ? standing.LastOrDefault() : null;
    }
}
