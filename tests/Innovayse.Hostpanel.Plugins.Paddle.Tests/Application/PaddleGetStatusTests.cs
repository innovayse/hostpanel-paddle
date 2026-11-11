using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>Reading the state of a payment: what counts as paid, declined or still open.</summary>
public class PaddleGetStatusTests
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
    }

    /// <summary>A zero-decimal currency is reported to the minor unit without any scaling.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAZeroDecimalAmountAsIs()
    {
        var harness = new GatewayHarness();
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

    /// <summary>A paid transaction in a currency the plugin does not know reports no amount, so the host cannot be told a wrong one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsNoAmountForAnUnknownCurrency()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("completed", "1050", "XYZ"));

        var result = await harness.Gateway.GetStatusAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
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
}
