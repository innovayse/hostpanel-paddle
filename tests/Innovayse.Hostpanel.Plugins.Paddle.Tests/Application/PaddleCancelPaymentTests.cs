using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>Canceling a transaction that is not paid.</summary>
public sealed class PaddleCancelPaymentTests
{
    /// <summary>Builds a harness whose transaction has a status.</summary>
    /// <param name="status">The transaction status word.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWithTransaction(string status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction(status));
        return harness;
    }

    /// <summary>A draft or ready transaction is canceled with a patch that carries the status only.</summary>
    /// <param name="status">The status word before the cancel.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("ready")]
    [InlineData("draft")]
    public async Task CancelPaymentAsync_AnUnpaidTransaction_IsCanceled(string status)
    {
        var harness = HarnessWithTransaction(status);
        harness.Handler.Reply(HttpMethod.Patch, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("canceled"));

        var result = await harness.Gateway.CancelPaymentAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(PaddleSamples.TransactionId, result.GatewayReference);
        var sent = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Patch);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("canceled", Assert.Single(body.RootElement.EnumerateObject()).Value.GetString());
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
    }

    /// <summary>A transaction that is already canceled is answered without a second call, so a repeat changes nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_AnAlreadyCanceledTransaction_IsAnsweredWithoutACall()
    {
        var harness = HarnessWithTransaction("canceled");

        var result = await harness.Gateway.CancelPaymentAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Patch, PaddleSamples.TransactionPath));
    }

    /// <summary>A paid transaction, and one in a status this plugin does not act on, cannot be canceled and nothing is sent.</summary>
    /// <param name="status">The status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("paid")]
    [InlineData("completed")]
    [InlineData("billed")]
    [InlineData("past_due")]
    [InlineData("something_new")]
    public async Task CancelPaymentAsync_ATransactionThatCannotBeCanceled_IsNotCancellable(string status)
    {
        var harness = HarnessWithTransaction(status);

        var result = await harness.Gateway.CancelPaymentAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Patch, PaddleSamples.TransactionPath));
    }

    /// <summary>When Paddle refuses the cancel, for example because the payer just paid, the refusal is raised without the key or Paddle's detail.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_WhenPaddleRefuses_RaisesWithoutSecrets()
    {
        var harness = HarnessWithTransaction("ready");
        harness.Handler.Reply(HttpMethod.Patch, PaddleSamples.TransactionPath, HttpStatusCode.Conflict, PaddleSamples.Error("transaction_cannot_be_canceled"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(
            () => harness.Gateway.CancelPaymentAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.Refused, ex.Kind);
        Assert.Equal(409, ex.HttpStatus);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-DETAIL", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An answer that does not show the transaction as canceled is never reported as a cancel.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_WhenTheAnswerIsNotCanceled_Raises()
    {
        var harness = HarnessWithTransaction("ready");
        harness.Handler.Reply(HttpMethod.Patch, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("ready"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(
            () => harness.Gateway.CancelPaymentAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.NotCanceled, ex.Kind);
    }

    /// <summary>An empty order id is refused before Paddle is called.</summary>
    /// <param name="orderId">The order id.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task CancelPaymentAsync_AnEmptyOrderId_IsRefused(string orderId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.CancelPaymentAsync(orderId, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
