using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Paddle Billing APIs this plugin uses: transactions and adjustments. It turns every
/// failure into a <see cref="PaddleApiException"/> and never logs or reports the API key or a response body.
/// </summary>
internal sealed class PaddleApiClient : IPaddleApi
{
    /// <summary>The media type of every request body and of the answer this plugin asks for.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The scheme of the API key.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The header that pins the version of the Paddle API the plugin was written against.</summary>
    private const string VersionHeader = "Paddle-Version";

    /// <summary>The version of the Paddle Billing API.</summary>
    private const string ApiVersion = "1";

    /// <summary>The most bytes of an answer of Paddle that are read; a longer body is a transport failure.</summary>
    private const int MaxResponseBytes = 1024 * 1024;

    /// <summary>The longest the headers, and then the body, of one call may take before it fails.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How the JSON answers of Paddle are read: property names are given on the wire records.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>HTTP client used for every call to Paddle.</summary>
    private readonly HttpClient _http;

    /// <summary>The SDK helper that sends under a deadline, checks the final host and reads a bounded body.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>The environment and the API key.</summary>
    private readonly PaddleClientOptions _options;

    /// <summary>Structured logger; the key and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="pluginHttp">The SDK helper every call is sent and read through.</param>
    /// <param name="options">The environment and API key.</param>
    /// <param name="logger">Structured logger.</param>
    public PaddleApiClient(HttpClient http, PluginHttp pluginHttp, PaddleClientOptions options, ILogger logger)
    {
        _http = http;
        _pluginHttp = pluginHttp;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached.</exception>
    public async Task<PaddleTransaction> CreateTransactionAsync(
        PaymentInstruction instruction, PaddleCurrency currency, PaddleTaxCategory taxCategory, string? customerId, CancellationToken ct)
    {
        var body = PaddleRequests.CreateTransaction(instruction, currency, taxCategory, customerId);
        var text = await SendAsync(HttpMethod.Post, PaddleEndpoints.Transactions, PaddleOperations.CreateTransaction, body, ct);
        return Read<PaddleTransactionWire>(text, PaddleOperations.CreateTransaction).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached, or holds more customers for the address than one page.</exception>
    public async Task<string?> FindCustomerIdAsync(string email, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, PaddleEndpoints.CustomersOf(email), PaddleOperations.FindCustomer, null, ct);
        var page = ReadEnvelope<IReadOnlyList<PaddleCustomerWire>>(text, PaddleOperations.FindCustomer);
        return page.Data?.Select(c => c.Id).FirstOrDefault(id => !string.IsNullOrEmpty(id));
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached, or answered no customer id.</exception>
    public async Task<string> CreateCustomerAsync(string email, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Post, PaddleEndpoints.Customers, PaddleOperations.CreateCustomer, PaddleRequests.CreateCustomer(email), ct);
        var id = Read<PaddleCustomerWire>(text, PaddleOperations.CreateCustomer).Id;
        return string.IsNullOrEmpty(id)
            ? throw new PaddleApiException(PaddleOperations.CreateCustomer, PaddleFailureKind.UnreadableAnswer)
            : id;
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached, or its answer does not show the transaction as canceled.</exception>
    public async Task CancelTransactionAsync(string transactionId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Patch, PaddleEndpoints.Transaction(transactionId), PaddleOperations.CancelTransaction, PaddleRequests.CancelTransaction(), ct);
        var transaction = Read<PaddleTransactionWire>(text, PaddleOperations.CancelTransaction).ToDomain();
        if (transaction.StatusKind != PaddleTransactionStatus.Canceled)
        {
            throw new PaddleApiException(PaddleOperations.CancelTransaction, PaddleFailureKind.NotCanceled);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached.</exception>
    public async Task CheckConnectionAsync(CancellationToken ct)
    {
        await SendAsync(HttpMethod.Get, PaddleEndpoints.EventTypes, PaddleOperations.CheckConnection, null, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached.</exception>
    public async Task<PaddleTransaction> GetTransactionAsync(string transactionId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, PaddleEndpoints.Transaction(transactionId), PaddleOperations.GetTransaction, null, ct);
        return Read<PaddleTransactionWire>(text, PaddleOperations.GetTransaction).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">
    /// Paddle refused the call or could not be reached, or holds more refunds than one page: the list would then be
    /// incomplete, and a retried refund could not be told from a new one.
    /// </exception>
    public async Task<IReadOnlyList<PaddleAdjustment>> ListRefundsAsync(string transactionId, CancellationToken ct)
    {
        var text = await SendAsync(HttpMethod.Get, PaddleEndpoints.RefundsOf(transactionId), PaddleOperations.ListRefunds, null, ct);
        var page = ReadEnvelope<IReadOnlyList<PaddleAdjustmentWire>>(text, PaddleOperations.ListRefunds);
        if (page.Meta?.Pagination?.HasMore == true)
        {
            throw new PaddleApiException(PaddleOperations.ListRefunds, PaddleFailureKind.IncompleteRefundList, requestId: page.Meta.RequestId);
        }

        return (page.Data ?? []).Select(a => a.ToDomain()).ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached.</exception>
    public async Task<PaddleAdjustment> CreateRefundAsync(string transactionId, string lineItemId, long amountMinor, string reason, CancellationToken ct)
    {
        var body = PaddleRequests.Refund(transactionId, lineItemId, amountMinor, reason);
        var text = await SendAsync(HttpMethod.Post, PaddleEndpoints.Adjustments, PaddleOperations.CreateRefund, body, ct);
        return Read<PaddleAdjustmentWire>(text, PaddleOperations.CreateRefund).ToDomain();
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the environment's host, with its query.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.</param>
    /// <returns>The response body text.</returns>
    /// <exception cref="PaddleApiException">Paddle answered with a failure status, or could not be reached in time.</exception>
    private async Task<string> SendAsync(HttpMethod method, string path, string operation, string? jsonBody, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(PaddleEndpoints.BaseAddress(_options.Mode) + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _options.ApiKey);
        request.Headers.TryAddWithoutValidation(VersionHeader, ApiVersion);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, request.RequestUri!);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, (int)response.StatusCode, text);
        }
        catch (PluginHttpException ex)
        {
            throw Transport(operation, ex);
        }
    }

    /// <summary>Maps a failed transport step to the error.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="ex">The SDK exception; its fixed message holds no address, so only its fault is logged.</param>
    /// <returns>The exception to throw.</returns>
    private PaddleApiException Transport(string operation, PluginHttpException ex)
    {
        _logger.LogWarning("Paddle {Operation} failed in transport: {Fault}", operation, ex.Fault);
        return new PaddleApiException(operation, PaddleFailureKind.Transport);
    }

    /// <summary>Builds the exception for a failure answer, taking only the error code and request id from the body.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status.</param>
    /// <param name="text">The response body text; read for the two safe fields and discarded.</param>
    /// <returns>The exception.</returns>
    private PaddleApiException Failure(string operation, int httpStatus, string text)
    {
        string? code = null;
        string? requestId = null;
        try
        {
            var error = JsonSerializer.Deserialize<PaddleErrorWire>(text, JsonOptions);
            code = error?.Error?.Code;
            requestId = error?.Meta?.RequestId;
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning(
            "Paddle {Operation} answered HTTP {Status} {ErrorCode} (request id {RequestId})",
            operation,
            httpStatus,
            code,
            requestId);
        return new PaddleApiException(operation, httpStatus == (int)HttpStatusCode.NotFound ? PaddleFailureKind.NotFound : PaddleFailureKind.Refused,
            httpStatus,
            code,
            requestId);
    }

    /// <summary>Reads a success body into its envelope.</summary>
    /// <typeparam name="T">The wire shape of the <c>data</c> member.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The envelope.</returns>
    /// <exception cref="PaddleApiException">The body is not the JSON the call promises.</exception>
    private static PaddleEnvelopeWire<T> ReadEnvelope<T>(string text, string operation)
    {
        try
        {
            return JsonSerializer.Deserialize<PaddleEnvelopeWire<T>>(text, JsonOptions)
                ?? throw new PaddleApiException(operation, PaddleFailureKind.UnreadableAnswer);
        }
        catch (JsonException ex)
        {
            throw new PaddleApiException(operation, PaddleFailureKind.UnreadableAnswer, innerException: ex);
        }
    }

    /// <summary>Reads a success body into the resource it carries.</summary>
    /// <typeparam name="T">The wire record of the resource.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The resource.</returns>
    /// <exception cref="PaddleApiException">The body is not the JSON the call promises or has no <c>data</c>.</exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        return ReadEnvelope<T>(text, operation).Data
            ?? throw new PaddleApiException(operation, PaddleFailureKind.UnreadableAnswer);
    }
}
