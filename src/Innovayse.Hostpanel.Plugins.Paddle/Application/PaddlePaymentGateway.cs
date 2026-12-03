using System.Net;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>
/// Paddle payment gateway plugin (Paddle Billing). A payment is a Paddle transaction for one invoice amount
/// that is not in the product catalog; the payer is sent to the checkout address Paddle returns and pays there. Paddle
/// is the merchant of record: it sells to the payer, calculates and collects the tax and pays the merchant out. The
/// plugin reads the transaction when the host asks for the status, and refunds through adjustments on request. Payments
/// settle only through that status call, which always reads Paddle's own state; a signed notification (see
/// <see cref="PaddleWebhookEndpoint"/>) only asks the host to make that read sooner. When the host knows the payer's
/// e-mail address the transaction is made for that Paddle customer, which is found by the address or created. An
/// unpaid transaction can be canceled
/// (<see cref="IPaymentCancelPlugin"/>), and the admin's Test Connection button makes a real authenticated call
/// (<see cref="IPluginStatus"/>). Configured from the admin Integrations page through the <c>integration:paddle:*</c>
/// settings.
/// </summary>
public sealed class PaddlePaymentGateway : PaymentGatewayBase, IPaymentCancelPlugin, IPluginStatus, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "paddle";

    /// <summary>The currency used until an administrator picks another, so a fresh install charges nothing
    /// unexpected.</summary>
    private const string DefaultCurrency = "USD";

    /// <summary>The <c>mode</c> setting value that selects Paddle's sandbox.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects Paddle's live environment.</summary>
    private const string LiveModeName = "live";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<PaddlePaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Paddle.</summary>
    private readonly HttpClient _http;

    /// <summary>The SDK helper every call to Paddle is sent and read through, on the clock the gateway was
    /// given.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>The clock the request timeouts and the age of a notification run on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public PaddlePaymentGateway(
        IConfiguration configuration,
        ILogger<PaddlePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and the clock its request timeouts run
    /// on, so a test drives the clock. Internal on purpose, so the activator only ever sees the factory constructor (a
    /// bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Paddle calls.</param>
    /// <param name="time">The clock the request timeouts run on.</param>
    internal PaddlePaymentGateway(
        IConfiguration configuration,
        ILogger<PaddlePaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(time);

        _logger = logger;
        _http = httpClient;
        _pluginHttp = new PluginHttp(time);
        _time = time;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <remarks>
    /// Paddle charges in any of its supported currencies on the same account, so every one of them is accepted and each
    /// invoice is charged in its own currency (<see cref="PaymentInstruction.Currency"/>). The <c>currency</c> setting is
    /// only the fallback for a host that does not say which currency to charge in.
    /// </remarks>
    public bool AcceptsCurrency(string currencyNumeric) => PaddleCurrencies.FromNumeric(currencyNumeric) is not null;

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The address Paddle returned for the payer does not open the
    /// transaction that was created.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var client = CreateClient();
        var customerId = await EnsureCustomerAsync(client, instruction.PayerEmail, ct);
        var transaction = await client.CreateTransactionAsync(
            instruction, ChargeCurrency(instruction), ConfiguredTaxCategory(), customerId, ct);

        // The payer is sent to the address Paddle names. The host name is not pinned, because Paddle opens the checkout
        // on the merchant's own payment link; the address must be https and open this very transaction.
        if (string.IsNullOrEmpty(transaction.Id) || !PaddleCheckoutUrls.Opens(transaction.CheckoutUrl, transaction.Id))
        {
            throw new InvalidOperationException(
                "Paddle: the checkout address does not open the transaction that was created.");
        }

        return new PaymentSession(transaction.Id, transaction.CheckoutUrl);
    }

    /// <inheritdoc/>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        PaddleTransaction transaction;
        try
        {
            transaction = await CreateClient().GetTransactionAsync(gatewayOrderId, ct);
        }
        catch (PaddleApiException ex) when (ex.Kind == PaddleFailureKind.NotFound)
        {
            return PaddleTransactionStatusMapper.NotFound(ex.ErrorCode).Status;
        }

        var reading = PaddleTransactionStatusMapper.Map(transaction, gatewayOrderId);
        if (reading.PaidAnswerUnusable)
        {
            _logger.LogWarning(
                "Paddle reports transaction {TransactionId} as paid, but the answer does not match the request "
                + "or carries no usable amount, so it is kept pending",
                gatewayOrderId);
        }

        return reading.Status;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Paddle has no idempotency key for an adjustment. The host's <see cref="RefundInstruction.RefundId"/>
    /// is written into the adjustment's reason, and a retry finds its own adjustment by that id, exactly, and answers
    /// it instead of making a second one. No other adjustment is taken for it, so a refund made by hand in the Paddle
    /// dashboard is never mistaken for the host's.
    /// </remarks>
    /// <exception cref="ArgumentException">The order id or the refund id is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The transaction holds no paid amount that can be
    /// refunded.</exception>
    /// <exception cref="PaddleApiException">Paddle refused the refund or could not be reached, or the refund did not
    /// happen.</exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instruction), instruction.AmountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var transaction = await client.GetTransactionAsync(instruction.GatewayOrderId, ct);
        if (!PaddleTransactionStatusMapper.IsPaidStatus(transaction) || string.IsNullOrEmpty(transaction.LineItemId))
        {
            throw new InvalidOperationException("Paddle: the transaction has no paid amount that can be refunded.");
        }

        var earlierRefunds = await client.ListRefundsAsync(instruction.GatewayOrderId, ct);
        if (PaddleRefundLedger.FindEarlier(earlierRefunds, instruction.RefundId)?.Id is { Length: > 0 } earlierId)
        {
            return earlierId;
        }

        // Paddle itself refuses a refund beyond what was paid, so a repeated call cannot over-refund the transaction.
        var adjustment = await client.CreateRefundAsync(
            instruction.GatewayOrderId,
            transaction.LineItemId,
            instruction.AmountMinor,
            PaddleRefundLedger.ReasonFor(instruction.RefundId),
            ct);
        if (string.IsNullOrEmpty(adjustment.Id) || !PaddleRefundLedger.Counts(adjustment))
        {
            _logger.LogWarning(
                "Paddle refund of transaction {TransactionId} ended with status {Status}",
                instruction.GatewayOrderId,
                adjustment.Status);
            throw new PaddleApiException(PaddleOperations.CreateRefund, PaddleFailureKind.RefundNotDone);
        }

        return adjustment.Id;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Paddle cancels a transaction that is still a draft or ready for payment. The transaction is read
    /// first: one that is already canceled answers <see cref="PaymentCancelOutcome.AlreadyCancelled"/> without a second
    /// call, and one in any other status (paid, completed or a status this plugin does not act on) answers
    /// <see cref="PaymentCancelOutcome.NotCancellable"/>, because only a refund moves paid money back. A transaction
    /// that is paid between the read and the cancel is refused by Paddle, which is raised; the host asks again and
    /// reads it paid.
    /// </remarks>
    /// <exception cref="ArgumentException">The order id is empty.</exception>
    /// <exception cref="PaddleApiException">Paddle refused the call, could not be reached, or did not cancel the
    /// transaction.</exception>
    public async Task<PaymentCancelResult> CancelPaymentAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var client = CreateClient();
        var transaction = await client.GetTransactionAsync(gatewayOrderId, ct);
        switch (transaction.StatusKind)
        {
            case PaddleTransactionStatus.Canceled:
                return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, gatewayOrderId);
            case PaddleTransactionStatus.Draft:
            case PaddleTransactionStatus.Ready:
                await client.CancelTransactionAsync(gatewayOrderId, ct);
                return new PaymentCancelResult(PaymentCancelOutcome.Cancelled, gatewayOrderId);
            default:
                return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, gatewayOrderId);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the admin's Test Connection button. It makes a real authenticated call, so a wrong or
    /// misplaced API key shows as unavailable. A missing key, a key of the other environment or a setting that is not
    /// understood is unavailable and makes no call. The detail never carries a key or a Paddle body.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        IPaddleApi client;
        PaddleMode mode;
        try
        {
            mode = ConfiguredMode();
            client = CreateClient();
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            await client.CheckConnectionAsync(ct);
        }
        catch (PaddleApiException ex) when (IsKeyRefusal(ex))
        {
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"Paddle refused the API key for the {mode} environment.");
        }
        catch (PaddleApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"Paddle could not be asked: {ex.Message}");
        }

        return new PluginStatusReport(PluginHealth.Healthy, $"Paddle accepted the API key for the {mode} environment.");
    }

    /// <inheritdoc/>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        return await new PaddleWebhookEndpoint(
            GetConfig(PaddleConfigKeys.WebhookSecret), new PaddleEventReader(), _time, _logger).HandleAsync(call, ct);
    }

    /// <summary>Tells whether a failure is Paddle refusing the API key itself (401 or 403), as opposed to an outage or
    /// a limit.</summary>
    /// <param name="ex">The failure of a call to Paddle.</param>
    /// <returns><see langword="true"/> when Paddle answered 401 or 403.</returns>
    private static bool IsKeyRefusal(PaddleApiException ex)
    {
        return ex.Kind == PaddleFailureKind.Refused
            && (ex.HttpStatus == (int)HttpStatusCode.Unauthorized || ex.HttpStatus == (int)HttpStatusCode.Forbidden);
    }

    /// <summary>
    /// Finds the Paddle customer of the payer's e-mail address, or creates it, so the payer does not retype
    /// the address on the checkout, Paddle holds one customer for the payer and the payer's saved payment methods are
    /// reused.
    /// </summary>
    /// <param name="client">The Paddle client.</param>
    /// <param name="payerEmail">The e-mail address the host knows for the payer, or <see langword="null"/> when it
    /// knows none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer id, or <see langword="null"/> when the host gave no address and the payer stays
    /// anonymous.</returns>
    /// <exception cref="PaddleApiException">Paddle refused the call or could not be reached.</exception>
    private static async Task<string?> EnsureCustomerAsync(IPaddleApi client, string? payerEmail, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(payerEmail))
        {
            return null;
        }

        var email = payerEmail.Trim();
        return await client.FindCustomerIdAsync(email, ct) ?? await client.CreateCustomerAsync(email, ct);
    }

    /// <summary>Gets the low-level client for the plugin's current settings.</summary>
    /// <returns>A configured <see cref="IPaddleApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The API key is missing, the mode is not understood, or the key does
    /// not belong to the environment of the mode.</exception>
    private IPaddleApi CreateClient()
    {
        var mode = ConfiguredMode();
        var apiKey = Require(PaddleConfigKeys.ApiKey);

        // Fail closed before any call: a key must positively belong to the environment of the mode, so a live key is
        // never sent to the sandbox, a sandbox key never to live and a key of unknown origin never anywhere. The
        // message never carries the key.
        if (!PaddleApiKeys.Suits(mode, apiKey))
        {
            throw new InvalidOperationException(
                $"Paddle: the '{PaddleConfigKeys.ApiKey}' setting does not match the '{PaddleConfigKeys.Mode}' "
                + $"setting ({mode}): a sandbox key starts with {PaddleApiKeys.SandboxPrefix} "
                + $"and a live key with {PaddleApiKeys.LivePrefix}.");
        }

        return new PaddleApiClient(_http, _pluginHttp, new PaddleClientOptions(mode, apiKey), _logger);
    }

    /// <summary>Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no
    /// real money.</summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something other than <c>sandbox</c> or
    /// <c>live</c>.</exception>
    private PaddleMode ConfiguredMode()
    {
        var raw = GetConfig(PaddleConfigKeys.Mode)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return PaddleMode.Sandbox;
        }

        return raw.ToLowerInvariant() switch
        {
            SandboxModeName => PaddleMode.Sandbox,
            LiveModeName => PaddleMode.Live,
            _ => throw new InvalidOperationException(
                $"Paddle: the '{PaddleConfigKeys.Mode}' setting must be '{SandboxModeName}' or '{LiveModeName}'."),
        };
    }

    /// <summary>
    /// The currency a payment is charged in: the invoice currency the host sends, or the <c>currency</c> setting when the
    /// host sends none. It is read before anything is created at Paddle, so a currency Paddle does not take creates nothing.
    /// </summary>
    /// <param name="instruction">The payment instruction.</param>
    /// <returns>The currency.</returns>
    /// <exception cref="ArgumentException">The instruction names a currency this plugin does not charge in.</exception>
    private PaddleCurrency ChargeCurrency(PaymentInstruction instruction)
    {
        if (instruction.Currency is null)
        {
            return ConfiguredCurrency();
        }

        return PaddleCurrencies.FromNumeric(instruction.Currency)
            ?? throw new ArgumentException(
                $"Paddle: currency '{instruction.Currency}' is not one this plugin charges in.", nameof(instruction));
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to US dollars.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">The setting names a currency this plugin does not charge
    /// in.</exception>
    private PaddleCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(PaddleConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return PaddleCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Paddle: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>Reads the <c>tax_category</c> setting, defaulting to Paddle's standard category.</summary>
    /// <returns>The tax category.</returns>
    /// <exception cref="InvalidOperationException">The setting holds a word that is not a known tax
    /// category.</exception>
    private PaddleTaxCategory ConfiguredTaxCategory()
    {
        var raw = GetConfig(PaddleConfigKeys.TaxCategory)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return PaddleTaxCategory.Standard;
        }

        var category = PaddleWire.Parse(raw, PaddleTaxCategory.Unknown);
        return category == PaddleTaxCategory.Unknown
            ? throw new InvalidOperationException($"Paddle: '{raw}' is not a known tax category.")
            : category;
    }

    /// <summary>Reads a required setting, throwing when it is not configured.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or empty.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Paddle: '{key}' setting is required.")
            : value;
    }
}
