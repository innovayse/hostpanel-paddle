using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>Refunds through adjustments, and the retry of a refund Paddle already holds.</summary>
public sealed class PaddleRefundTests
{
    /// <summary>The path of the adjustments collection.</summary>
    private const string AdjustmentsPath = "/adjustments";

    /// <summary>A refund of 4.00 with nothing refunded before it.</summary>
    private static readonly RefundInstruction First = new(PaddleSamples.TransactionId, 400, "refund-1", AlreadyRefundedMinor: 0);

    /// <summary>Builds a harness whose transaction is completed.</summary>
    /// <param name="status">The transaction status word.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWithTransaction(string status = "completed")
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction(status));
        return harness;
    }

    /// <summary>A refund creates a partial refund adjustment on the transaction's line item for the exact amount and answers the adjustment id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_CreatesAPartialRefundAdjustment()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.Created, PaddleSamples.Adjustment());

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaddleSamples.AdjustmentId, reference);
        var sent = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal("refund", root.GetProperty("action").GetString());
        Assert.Equal("partial", root.GetProperty("type").GetString());
        Assert.Equal(PaddleSamples.TransactionId, root.GetProperty("transaction_id").GetString());
        Assert.Equal(PaddleSamples.RefundReason, root.GetProperty("reason").GetString());
        var item = Assert.Single(root.GetProperty("items").EnumerateArray());
        Assert.Equal(PaddleSamples.LineItemId, item.GetProperty("item_id").GetString());
        Assert.Equal("partial", item.GetProperty("type").GetString());
        Assert.Equal("400", item.GetProperty("amount").GetString());
    }

    /// <summary>An approved refund is accepted as well as one waiting for approval.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AcceptsAnApprovedRefund()
    {
        var harness = HarnessWithTransaction("paid");
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.Created, PaddleSamples.Adjustment("approved"));

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaddleSamples.AdjustmentId, reference);
    }

    /// <summary>A rejected or unknown refund status is raised, never reported as done.</summary>
    /// <param name="status">The adjustment status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("rejected")]
    [InlineData("reversed")]
    [InlineData("something_new")]
    public async Task RefundAsync_RaisesWhenTheRefundDidNotHappen(string status)
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.Created, PaddleSamples.Adjustment(status));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.RefundNotDone, ex.Kind);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(status, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>A transaction that is not paid has nothing to refund, and nothing is sent to the adjustments endpoint.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesATransactionThatIsNotPaid()
    {
        var harness = HarnessWithTransaction("ready");

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, AdjustmentsPath));
    }

    /// <summary>A refund amount that is not positive is refused before Paddle is called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesANonPositiveAmount()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(First with { AmountMinor = 0 }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A refund instruction with an empty or white space refund id is refused before Paddle is called, because the id is what makes a retry safe.</summary>
    /// <param name="refundId">The refund id.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task RefundAsync_RefusesAnEmptyRefundId(string refundId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(First with { RefundId = refundId }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The overload without a refund id is not supported, because a retry of it would refund twice; nothing is sent to Paddle. The plugin does not implement it, so the contract's default body refuses it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_TheOverloadWithoutARefundId_IsNotSupported()
    {
        var harness = HarnessWithTransaction();
        IPaymentPlugin plugin = harness.Gateway;

        await Assert.ThrowsAsync<NotSupportedException>(
            () => plugin.RefundAsync(PaddleSamples.TransactionId, 400, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A retry of a refund whose adjustment Paddle already holds answers that adjustment and creates nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswersTheEarlierRefundOnARetry()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false, PaddleSamples.AdjustmentObject()));

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaddleSamples.AdjustmentId, reference);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, AdjustmentsPath));
    }

    /// <summary>A refund under a new refund id is made even when an earlier refund of the same size is on record, because only an adjustment that carries the same refund id counts as a retry.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_MakesANewRefundWhenTheRefundIdIsNotOnRecord()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false, PaddleSamples.AdjustmentObject()));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.Created, PaddleSamples.Adjustment());

        await harness.Gateway.RefundAsync(First with { RefundId = "refund-2" }, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, AdjustmentsPath));
    }

    /// <summary>A standing adjustment that does not carry the refund id, such as a refund made by hand in the dashboard, is never taken for the host refund, so the refund is made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_NeverTakesAnAdjustmentWithoutTheIdForTheRefund()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(
            HttpMethod.Get,
            AdjustmentsPath,
            HttpStatusCode.OK,
            PaddleSamples.AdjustmentList(false, PaddleSamples.AdjustmentObject(id: "adj_by_hand", reason: "Refund issued by hand")));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.Created, PaddleSamples.Adjustment());

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaddleSamples.AdjustmentId, reference);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, AdjustmentsPath));
    }

    /// <summary>A rejected earlier adjustment is not a refund, so the retry creates a new one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_IgnoresARejectedEarlierAdjustment()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false, PaddleSamples.AdjustmentObject(status: "rejected")));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.Created, PaddleSamples.Adjustment());

        await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, AdjustmentsPath));
    }

    /// <summary>When Paddle holds more refunds than one page the answer is incomplete, so the refund fails closed instead of risking a double refund.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FailsClosedWhenTheRefundListIsIncomplete()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(true, PaddleSamples.AdjustmentObject()));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.IncompleteRefundList, ex.Kind);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, AdjustmentsPath));
    }

    /// <summary>A refusal by Paddle is raised without the key or Paddle's detail.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesPaddleRefusalsWithoutSecrets()
    {
        var harness = HarnessWithTransaction();
        harness.Handler.Reply(HttpMethod.Get, AdjustmentsPath, HttpStatusCode.OK, PaddleSamples.AdjustmentList(false));
        harness.Handler.Reply(HttpMethod.Post, AdjustmentsPath, HttpStatusCode.BadRequest, PaddleSamples.Error("adjustment_total_exceeds_remaining"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.Refused, ex.Kind);
        Assert.Equal("adjustment_total_exceeds_remaining", ex.ErrorCode);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-DETAIL", ex.ToString(), StringComparison.Ordinal);
    }
}
