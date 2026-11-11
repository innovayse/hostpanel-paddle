using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Telling a retried refund from a new one by the total Paddle reports.</summary>
public class PaddleRefundLedgerTests
{
    /// <summary>With no refund on record nothing is earlier.</summary>
    [Fact]
    public void FindEarlier_ReturnsNullWithoutRefunds()
    {
        Assert.Null(PaddleRefundLedger.FindEarlier([], 0, 400));
    }

    /// <summary>When the standing total covers the recorded amount plus this refund, the newest standing adjustment is the earlier refund.</summary>
    [Fact]
    public void FindEarlier_FindsTheRefundThatAlreadyHappened()
    {
        PaddleAdjustment[] adjustments =
        [
            new("adj_1", "approved", "300"),
            new("adj_2", "pending_approval", "400"),
        ];

        var earlier = PaddleRefundLedger.FindEarlier(adjustments, 300, 400);

        Assert.Equal("adj_2", earlier?.Id);
    }

    /// <summary>When the total does not yet cover this refund it is a new one.</summary>
    [Fact]
    public void FindEarlier_ReturnsNullWhenTheTotalDoesNotCoverTheRefund()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "approved", "300")];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, 300, 400));
    }

    /// <summary>A rejected or reversed adjustment moved no money and never counts.</summary>
    [Fact]
    public void FindEarlier_IgnoresRejectedAndReversedAdjustments()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "rejected", "400"), new("adj_2", "reversed", "400")];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, 0, 400));
        Assert.False(PaddleRefundLedger.Counts(adjustments[0]));
        Assert.False(PaddleRefundLedger.Counts(adjustments[1]));
    }
}
