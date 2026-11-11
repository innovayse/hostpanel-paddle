using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Telling a retried refund from a new one: by the refund id in the reason first, by the reported total as a fallback.</summary>
public class PaddleRefundLedgerTests
{
    /// <summary>The refund id the tests retry.</summary>
    private const string RefundId = "refund-1";

    /// <summary>The reason the plugin writes for <see cref="RefundId"/>.</summary>
    private static readonly string Reason = PaddleRefundLedger.ReasonFor(RefundId);

    /// <summary>The reason names the refund id exactly, and an empty id is refused.</summary>
    [Fact]
    public void ReasonFor_NamesTheRefundId()
    {
        Assert.EndsWith(RefundId, Reason, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => PaddleRefundLedger.ReasonFor(" "));
    }

    /// <summary>With no refund on record nothing is earlier.</summary>
    [Fact]
    public void FindEarlier_ReturnsNullWithoutRefunds()
    {
        Assert.Null(PaddleRefundLedger.FindEarlier([], RefundId, 0, 400));
    }

    /// <summary>An adjustment that carries the refund id is the earlier refund, even when the totals would not say so.</summary>
    [Fact]
    public void FindEarlier_MatchesTheRefundIdExactly()
    {
        PaddleAdjustment[] adjustments =
        [
            new("adj_1", "approved", "100", "Refund issued by the merchant, reference refund-10"),
            new("adj_2", "approved", "100", Reason),
            new("adj_3", "approved", "100", "Refund issued by the merchant, reference other"),
        ];

        var earlier = PaddleRefundLedger.FindEarlier(adjustments, RefundId, 5000, 400);

        Assert.Equal("adj_2", earlier?.Id);
    }

    /// <summary>A rejected adjustment with the refund id moved no money, so it is not the earlier refund.</summary>
    [Fact]
    public void FindEarlier_IgnoresARejectedAdjustmentWithTheRefundId()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "rejected", "400", Reason)];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, RefundId, 0, 400));
    }

    /// <summary>Without the id, the standing total that covers the recorded amount plus this refund identifies the newest standing adjustment.</summary>
    [Fact]
    public void FindEarlier_FallsBackToTheTotalWhenNoAdjustmentCarriesTheId()
    {
        PaddleAdjustment[] adjustments =
        [
            new("adj_1", "approved", "300", null),
            new("adj_2", "pending_approval", "400", null),
        ];

        var earlier = PaddleRefundLedger.FindEarlier(adjustments, RefundId, 300, 400);

        Assert.Equal("adj_2", earlier?.Id);
    }

    /// <summary>When the total does not yet cover this refund it is a new one.</summary>
    [Fact]
    public void FindEarlier_ReturnsNullWhenTheTotalDoesNotCoverTheRefund()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "approved", "300", null)];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, RefundId, 300, 400));
    }

    /// <summary>A rejected or reversed adjustment moved no money and never counts.</summary>
    [Fact]
    public void FindEarlier_IgnoresRejectedAndReversedAdjustments()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "rejected", "400", null), new("adj_2", "reversed", "400", null)];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, RefundId, 0, 400));
        Assert.False(PaddleRefundLedger.Counts(adjustments[0]));
        Assert.False(PaddleRefundLedger.Counts(adjustments[1]));
    }
}
