using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Telling a retried refund from a new one by the refund id in the reason, and by nothing else.</summary>
public sealed class PaddleRefundLedgerTests
{
    /// <summary>The refund id the tests retry.</summary>
    private const string RefundId = "refund-1";

    /// <summary>The reason the plugin writes for <see cref="RefundId"/>.</summary>
    private static readonly string Reason = PaddleRefundLedger.ReasonFor(RefundId);

    /// <summary>The reason of a refund names its refund id.</summary>
    [Fact]
    public void ReasonFor_WithARefundId_NamesIt()
    {
        Assert.EndsWith(RefundId, Reason, StringComparison.Ordinal);
    }

    /// <summary>A refund without a refund id (null) gets a reason that names none.</summary>
    [Fact]
    public void ReasonFor_WithoutARefundId_NamesNone()
    {
        Assert.DoesNotContain("reference", PaddleRefundLedger.ReasonFor(null), StringComparison.Ordinal);
    }

    /// <summary>An empty or white space refund id is refused, because only null means there is no refund id.</summary>
    /// <param name="refundId">The refund id.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ReasonFor_WithAnEmptyRefundId_IsRefused(string refundId)
    {
        Assert.Throws<ArgumentException>(() => PaddleRefundLedger.ReasonFor(refundId));
    }

    /// <summary>With no refund on record nothing is earlier.</summary>
    [Fact]
    public void FindEarlier_ReturnsNullWithoutRefunds()
    {
        Assert.Null(PaddleRefundLedger.FindEarlier([], RefundId));
    }

    /// <summary>An adjustment that carries the refund id exactly is the earlier refund, and a longer id that merely starts the same is not.</summary>
    [Fact]
    public void FindEarlier_MatchesTheRefundIdExactly()
    {
        PaddleAdjustment[] adjustments =
        [
            new("adj_1", "approved", "100", "Refund issued by the merchant, reference refund-10"),
            new("adj_2", "approved", "100", Reason),
            new("adj_3", "approved", "100", "Refund issued by the merchant, reference other"),
        ];

        Assert.Equal("adj_2", PaddleRefundLedger.FindEarlier(adjustments, RefundId)?.Id);
    }

    /// <summary>A rejected adjustment with the refund id moved no money, so it is not the earlier refund.</summary>
    [Fact]
    public void FindEarlier_IgnoresARejectedAdjustmentWithTheRefundId()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "rejected", "400", Reason)];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, RefundId));
    }

    /// <summary>A standing adjustment without the refund id, such as a refund made by hand, is never taken for the host's refund whatever its amount.</summary>
    [Fact]
    public void FindEarlier_NeverTakesAnAdjustmentThatDoesNotCarryTheId()
    {
        PaddleAdjustment[] adjustments = [new("adj_1", "approved", "400", "Refund issued by hand"), new("adj_2", "approved", "400", null)];

        Assert.Null(PaddleRefundLedger.FindEarlier(adjustments, RefundId));
    }

    /// <summary>An adjustment waiting for approval, or approved, stands as a refund.</summary>
    [Fact]
    public void Counts_ForAStandingAdjustment_IsTrue()
    {
        Assert.True(PaddleRefundLedger.Counts(new PaddleAdjustment("adj_1", "pending_approval", "400", null)));
        Assert.True(PaddleRefundLedger.Counts(new PaddleAdjustment("adj_2", "approved", "400", null)));
    }

    /// <summary>A rejected or reversed adjustment never counts as a refund.</summary>
    [Fact]
    public void Counts_ForARejectedOrReversedAdjustment_IsFalse()
    {
        Assert.False(PaddleRefundLedger.Counts(new PaddleAdjustment("adj_1", "rejected", "400", null)));
        Assert.False(PaddleRefundLedger.Counts(new PaddleAdjustment("adj_2", "reversed", "400", null)));
    }
}
