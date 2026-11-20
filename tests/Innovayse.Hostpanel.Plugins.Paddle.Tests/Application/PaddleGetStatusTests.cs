using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>Reading the state of a payment: what counts as paid, declined or still open.</summary>
public sealed class PaddleGetStatusTests
{
    /// <summary>A paid or completed transaction is paid, with the transaction id, the amount and the numeric currency the host compares with the invoice.</summary>
    /// <param name="status">The Paddle status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("paid")]
    [InlineData("completed")]
    public async Task GetStatusAsync_ReportsAPaidTransaction(string status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction(status));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(PaddleSamples.TransactionId, result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        Assert.Equal(status, result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>A zero-decimal currency is reported to the minor unit without any scaling.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAZeroDecimalAmountAsIs()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Currency] = "JPY" });
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("completed", "1500", "JPY"));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(1500, result.AmountMinor);
        Assert.Equal("392", result.Currency);
    }

    /// <summary>A transaction still open, overdue or in a state nobody knows is pending, and an unknown word is never paid.</summary>
    /// <param name="status">The Paddle status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("draft")]
    [InlineData("ready")]
    [InlineData("billed")]
    [InlineData("past_due")]
    [InlineData("something_new")]
    public async Task GetStatusAsync_ReportsAnOpenTransactionAsPending(string status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction(status));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A canceled transaction is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsACanceledTransactionAsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("canceled"));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
    }

    /// <summary>
    /// A paid transaction whose answer is not the one asked for, or carries no currency, an unknown or other currency, or no
    /// usable total, is never paid: it stays pending, because a payment must not be credited without an amount.
    /// </summary>
    /// <param name="total">The total in the answer, or <see langword="null"/> for none.</param>
    /// <param name="currency">The currency in the answer, or <see langword="null"/> for none.</param>
    /// <param name="id">The transaction id in the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("1050", null, PaddleSamples.TransactionId)]
    [InlineData("1050", "XYZ", PaddleSamples.TransactionId)]
    [InlineData("1050", "EUR", PaddleSamples.TransactionId)]
    [InlineData(null, "USD", PaddleSamples.TransactionId)]
    [InlineData("abc", "USD", PaddleSamples.TransactionId)]
    [InlineData("10.50", "USD", PaddleSamples.TransactionId)]
    [InlineData("0", "USD", PaddleSamples.TransactionId)]
    [InlineData("1050", "USD", null)]
    [InlineData("1050", "USD", "txn_other")]
    public async Task GetStatusAsync_KeepsAnUnusablePaidAnswerPending(string? total, string? currency, string? id)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("completed", total, currency, id));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(PaddleSamples.TransactionId, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>A transaction id Paddle does not know is declined, like a session that never completed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAnUnknownTransactionAsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.NotFound, PaddleSamples.Error("not_found"));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
    }

    /// <summary>An outage is raised, so the host asks again instead of reading it as a decline.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesAnOutage()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.InternalServerError, PaddleSamples.Error("internal_error"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(500, ex.HttpStatus);
    }

    /// <summary>A call that is not answered in time is raised as a transport failure by the clock the gateway was given, without a real wait, so the host asks again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ASilentPaddle_IsRaisedAsATimeoutByTheInjectedClock()
    {
        var harness = new GatewayHarness();
        harness.Handler.Stall(HttpMethod.Get, PaddleSamples.TransactionPath);

        var call = harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);
        harness.Time.Advance(TimeSpan.FromSeconds(29));
        Assert.False(call.IsCompleted);
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => call);

        Assert.Equal(PaddleFailureKind.Transport, ex.Kind);
    }
}
