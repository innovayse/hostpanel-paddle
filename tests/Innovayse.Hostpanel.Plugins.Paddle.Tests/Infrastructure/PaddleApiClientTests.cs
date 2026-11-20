using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Infrastructure;

/// <summary>The low-level client: authentication, the version header, paths and what failures reveal.</summary>
public sealed class PaddleApiClientTests
{
    /// <summary>Builds a client against a fake Paddle.</summary>
    /// <param name="handler">The fake Paddle.</param>
    /// <param name="mode">The environment.</param>
    /// <param name="time">The clock the request timeout runs on; the system clock when <see langword="null"/>.</param>
    /// <returns>The client.</returns>
    private static PaddleApiClient CreateClient(FakeHttpMessageHandler handler, PaddleMode mode = PaddleMode.Sandbox, TimeProvider? time = null)
    {
        return new PaddleApiClient(
            new HttpClient(handler),
            new PluginHttp(time ?? TimeProvider.System),
            new PaddleClientOptions(mode, GatewayHarness.ApiKey),
            NullLogger.Instance);
    }

    /// <summary>Every call carries the API key as a bearer token and pins the API version; no token request is made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_AuthenticatesWithTheApiKeyAndPinsTheVersion()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("ready"));

        var transaction = await CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
        Assert.Equal("1", sent.Headers["Paddle-Version"]);
        Assert.Equal(PaddleSamples.TransactionId, transaction.Id);
        Assert.Equal(PaddleSamples.LineItemId, transaction.LineItemId);
        Assert.Equal("1050", transaction.Total);
    }

    /// <summary>The live mode calls the live host.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_CallsTheLiveHostInLiveMode()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("ready"));

        await CreateClient(handler, PaddleMode.Live).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal("api.paddle.com", handler.Requests.Single().Host);
    }

    /// <summary>A failure carries the status, the error code and the request id, and neither the key nor Paddle's free text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_ReportsAFailureWithoutTheKeyOrTheDetail()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.Forbidden, PaddleSamples.Error("forbidden"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.Refused, ex.Kind);
        Assert.Equal(403, ex.HttpStatus);
        Assert.Equal("forbidden", ex.ErrorCode);
        Assert.Equal("req-err", ex.RequestId);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-DETAIL", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A call that times out, with the caller not cancelling, fails as a transport failure.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_WhenTheCallTimesOut_RaisesATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(HttpMethod.Get, PaddleSamples.TransactionPath, new TaskCanceledException());

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.Transport, ex.Kind);
        Assert.Equal(0, ex.HttpStatus);
    }

    /// <summary>A broken connection fails as a transport failure and the message does not carry the key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_WhenTheConnectionBreaks_RaisesATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(HttpMethod.Get, PaddleSamples.TransactionPath, new HttpRequestException("connection reset, key " + GatewayHarness.ApiKey));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.Transport, ex.Kind);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>An answer larger than the size limit is refused as a transport failure, not read into memory.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_WhenTheBodyIsOverTheLimit_RaisesATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, new string('a', 1024 * 1024 + 1));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(
            () => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.Transport, ex.Kind);
    }

    /// <summary>The client of the host transport does not follow a redirect.</summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>A cancellation the caller asked for stays a cancellation and is not turned into a transport failure.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_WhenTheCallerCancels_StaysACancellation()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, PaddleSamples.Transaction("ready"));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, cancelled.Token));
    }

    /// <summary>An unknown transaction is told apart from other refusals by its kind.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_WhenPaddleAnswers404_RaisesANotFoundFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.NotFound, PaddleSamples.Error("not_found"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.NotFound, ex.Kind);
        Assert.Equal(404, ex.HttpStatus);
    }

    /// <summary>An error page that is not JSON still fails with the status.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_ReportsTheStatusOfAnUnreadableErrorPage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(502, ex.HttpStatus);
        Assert.Null(ex.ErrorCode);
    }

    /// <summary>A success answer that is not JSON, or has no data, is a failure of the call.</summary>
    /// <param name="body">The answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("""{"meta":{"request_id":"r"}}""")]
    public async Task GetTransactionAsync_RaisesOnAnUnreadableSuccessBody(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaddleSamples.TransactionPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None));

        Assert.Equal(PaddleFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>The refund list is read in order with its totals.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_ReadsTheAdjustments()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/adjustments", HttpStatusCode.OK, PaddleSamples.AdjustmentList(false, PaddleSamples.AdjustmentObject("adj_a", "approved", "100"), PaddleSamples.AdjustmentObject("adj_b", "rejected", "200")));

        var list = await CreateClient(handler).ListRefundsAsync(PaddleSamples.TransactionId, CancellationToken.None);

        Assert.Equal(new[] { "adj_a", "adj_b" }, list.Select(a => a.Id).ToArray());
        Assert.Equal("100", list[0].Total);
    }

    /// <summary>A call that is not answered in time fails as a transport failure when the clock the client was given passes the timeout, with no real wait.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_ASilentPaddle_TimesOutOnTheGivenClock()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Stall(HttpMethod.Get, PaddleSamples.TransactionPath);
        var time = new FakeTimeProvider();

        var call = CreateClient(handler, time: time).GetTransactionAsync(PaddleSamples.TransactionId, CancellationToken.None);
        time.Advance(TimeSpan.FromSeconds(29));
        Assert.False(call.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(1));
        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => call);

        Assert.Equal(PaddleFailureKind.Transport, ex.Kind);
        Assert.Equal(0, ex.HttpStatus);
    }

    /// <summary>The customer of an e-mail address is the first one Paddle lists, and none is null.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindCustomerIdAsync_ReadsTheFirstCustomerOrNone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/customers", HttpStatusCode.OK, PaddleSamples.CustomerList(PaddleSamples.CustomerId, "ctm_other"));
        handler.Reply(HttpMethod.Get, "/customers", HttpStatusCode.OK, PaddleSamples.CustomerList());
        var client = CreateClient(handler);

        var found = await client.FindCustomerIdAsync("payer@example.com", CancellationToken.None);
        var missing = await client.FindCustomerIdAsync("payer@example.com", CancellationToken.None);

        Assert.Equal(PaddleSamples.CustomerId, found);
        Assert.Null(missing);
        Assert.All(handler.Requests, r => Assert.Equal("?email=payer%40example.com", r.Query));
    }

    /// <summary>A customer is created with a post of the e-mail address and the id of the answer is returned.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateCustomerAsync_ReturnsTheNewId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, "/customers", HttpStatusCode.Created, PaddleSamples.CustomerCreated());

        var id = await CreateClient(handler).CreateCustomerAsync("payer@example.com", CancellationToken.None);

        Assert.Equal(PaddleSamples.CustomerId, id);
        Assert.Equal("{\"email\":\"payer@example.com\"}", handler.Requests.Single().Body);
    }

    /// <summary>An answer to the customer post that names no id is an unreadable answer, never an empty id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateCustomerAsync_AnAnswerWithoutAnId_IsUnreadable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, "/customers", HttpStatusCode.Created, PaddleSamples.CustomerCreated(null));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => CreateClient(handler).CreateCustomerAsync("payer@example.com", CancellationToken.None));

        Assert.Equal(PaddleFailureKind.UnreadableAnswer, ex.Kind);
        Assert.DoesNotContain("payer@example.com", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The connection check is a read of the event types with the key, and an answer that is a success is enough.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CheckConnectionAsync_ReadsTheEventTypesWithTheKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/event-types", HttpStatusCode.OK, "{\"data\":[]}");

        await CreateClient(handler).CheckConnectionAsync(CancellationToken.None);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
    }

    /// <summary>The client options describe themselves without the key, so a log line cannot leak it.</summary>
    [Fact]
    public void ClientOptions_ToStringHidesTheKey()
    {
        var text = new PaddleClientOptions(PaddleMode.Live, "super-secret").ToString();

        Assert.DoesNotContain("super-secret", text, StringComparison.Ordinal);
        Assert.Contains("Live", text, StringComparison.Ordinal);
    }

    /// <summary>The options refuse an empty key.</summary>
    [Fact]
    public void ClientOptions_RefuseAnEmptyKey()
    {
        Assert.Throws<ArgumentException>(() => new PaddleClientOptions(PaddleMode.Sandbox, " "));
    }
}
