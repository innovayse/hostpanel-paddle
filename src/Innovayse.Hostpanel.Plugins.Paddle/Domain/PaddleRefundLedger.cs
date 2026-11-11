using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// Reads the refunds Paddle already holds for a transaction. Paddle has no idempotency key for an adjustment, so the host's
/// refund id is written into the adjustment's reason and a retry finds its own adjustment by it, exactly. No other
/// adjustment is ever taken for it, so a refund made by hand in the Paddle dashboard is never mistaken for the host's.
/// </summary>
internal static class PaddleRefundLedger
{
    /// <summary>The reason of a refund that has no refund id; Paddle requires a reason and may show it to the payer.</summary>
    private const string Reason = "Refund issued by the merchant";

    /// <summary>The text that follows <see cref="Reason"/> before the refund id.</summary>
    private const string ReferenceLead = ", reference ";

    /// <summary>Writes the reason of a refund.</summary>
    /// <param name="refundId">The host's stable refund id, or <see langword="null"/> for a refund that cannot be retried.</param>
    /// <returns>The reason text, naming the refund id when there is one.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is empty or white space; only <see langword="null"/> means no refund id.</exception>
    public static string ReasonFor(string? refundId)
    {
        if (refundId is null)
        {
            return Reason;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return Reason + ReferenceLead + refundId;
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
    /// <returns>The newest standing adjustment whose reason names <paramref name="refundId"/>, or <see langword="null"/> when there is none.</returns>
    public static PaddleAdjustment? FindEarlier(IReadOnlyList<PaddleAdjustment> adjustments, string refundId)
    {
        var reason = ReasonFor(refundId);
        return adjustments.LastOrDefault(a => Counts(a) && string.Equals(a.Reason, reason, StringComparison.Ordinal));
    }
}
