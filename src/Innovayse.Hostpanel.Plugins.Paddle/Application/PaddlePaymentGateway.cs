using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>
/// Paddle payment gateway plugin (Paddle Billing). A payment is a Paddle transaction for one invoice amount that is not in
/// the product catalog; the payer is sent to the checkout address Paddle returns and pays there. Paddle is the merchant of
/// record: it sells to the payer, calculates and collects the tax and pays the merchant out. The plugin reads the
/// transaction when the host asks for the status, and refunds through adjustments on request. Payments settle only through
/// that status call, which the host polls and which always reads Paddle's own state; the plugin takes no webhook. It does
/// not implement <see cref="IPaymentCancelPlugin"/>: an unpaid transaction needs no call and lapses on Paddle's side.
/// Configured from the admin Integrations page through the <c>integration:paddle:*</c> settings.
/// </summary>
public sealed class PaddlePaymentGateway : PaymentGatewayBase, IPaymentPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "paddle";

    /// <summary>The currency used until an administrator picks another, so a fresh install charges nothing unexpected.</summary>
    private const string DefaultCurrency = "USD";

    /// <summary>The <c>mode</c> setting value that selects Paddle's sandbox.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects Paddle's live environment.</summary>
    private const string LiveModeName = "live";

    /// <summary>The HTTP status Paddle answers for a transaction it does not know.</summary>
    private const int NotFoundStatus = 404;

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<PaddlePaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Paddle.</summary>
    private readonly HttpClient _http;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public PaddlePaymentGateway(
        IConfiguration configuration,
        ILogger<PaddlePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId))
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client. Internal on purpose, so the activator only
    /// ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Paddle calls.</param>
    internal PaddlePaymentGateway(
        IConfiguration configuration,
        ILogger<PaddlePaymentGateway> logger,
        HttpClient httpClient)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The address Paddle returned for the payer does not open the transaction that was created.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var transaction = await CreateClient().CreateTransactionAsync(instruction, ConfiguredCurrency(), ConfiguredTaxCategory(), ct);

        // The payer is sent to the address Paddle names. The host name is not pinned, because Paddle opens the checkout on
        // the merchant's own payment link; the address must be https and open this very transaction.
        if (string.IsNullOrEmpty(transaction.Id) || !PaddleCheckoutUrls.Opens(transaction.CheckoutUrl, transaction.Id))
        {
            throw new InvalidOperationException("Paddle: the checkout address does not open the transaction that was created.");
        }

        return new PaymentSession(transaction.Id, transaction.CheckoutUrl!);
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
        catch (PaddleApiException ex) when (ex.HttpStatus == NotFoundStatus)
        {
            // The session is unknown to Paddle: treated as declined, like a session that never completed.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, ex.ErrorCode);
        }

        var reading = PaddleTransactionStatusMapper.Map(transaction, gatewayOrderId, ConfiguredCurrency());
        if (reading.Outcome == PaddlePaymentOutcome.PaidAnswerUnusable)
        {
            _logger.LogWarning(
                "Paddle reports transaction {TransactionId} as paid, but the answer does not match the request or carries no usable amount, so it is kept pending",
                gatewayOrderId);
        }

        return reading.Status;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so it cannot tell a retry from a new refund and always makes one. The host calls
    /// <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return await RefundCoreAsync(gatewayOrderId, amountMinor, null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Paddle has no idempotency key for an adjustment. The host's <see cref="RefundInstruction.RefundId"/> is written into
    /// the adjustment's reason, and a retry finds its own adjustment by that id, exactly, and answers it instead of making a
    /// second one. No other adjustment is taken for it, so a refund made by hand in the Paddle dashboard is never mistaken
    /// for the host's.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundCoreAsync(instruction.GatewayOrderId, instruction.AmountMinor, instruction.RefundId, ct);
    }

    /// <summary>Refunds a paid transaction.</summary>
    /// <param name="gatewayOrderId">The Paddle transaction id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="refundId">The host's stable refund id, which makes a retry find its own adjustment, or <see langword="null"/> for a call that cannot be retried safely.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Paddle adjustment id; the same one on a retry of a refund that happened.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The transaction holds no paid amount that can be refunded.</exception>
    /// <exception cref="PaddleApiException">Paddle refused the refund or could not be reached, or the refund did not happen.</exception>
    private async Task<string> RefundCoreAsync(string gatewayOrderId, long amountMinor, string? refundId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var transaction = await client.GetTransactionAsync(gatewayOrderId, ct);
        if (!PaddleTransactionStatusMapper.IsPaidStatus(transaction) || string.IsNullOrEmpty(transaction.LineItemId))
        {
            throw new InvalidOperationException("Paddle: the transaction has no paid amount that can be refunded.");
        }

        if (!string.IsNullOrWhiteSpace(refundId)
            && PaddleRefundLedger.FindEarlier(await client.ListRefundsAsync(gatewayOrderId, ct), refundId)?.Id is { Length: > 0 } earlierId)
        {
            return earlierId;
        }

        // Paddle itself refuses a refund beyond what was paid, so a repeated call cannot over-refund the transaction.
        var adjustment = await client.CreateRefundAsync(
            gatewayOrderId, transaction.LineItemId, amountMinor, PaddleRefundLedger.ReasonFor(refundId), ct);
        if (string.IsNullOrEmpty(adjustment.Id) || !PaddleRefundLedger.Counts(adjustment))
        {
            _logger.LogWarning("Paddle refund of transaction {TransactionId} ended with status {Status}", gatewayOrderId, adjustment.Status);
            throw new PaddleApiException("create refund", PaddleApiException.TransportFailure, null, null);
        }

        return adjustment.Id;
    }

    /// <summary>Gets the low-level client for the plugin's current settings.</summary>
    /// <returns>A configured <see cref="IPaddleApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The API key is missing, the mode is not understood, or the key does not belong to the environment of the mode.</exception>
    private IPaddleApi CreateClient()
    {
        var mode = ConfiguredMode();
        var apiKey = Require(PaddleConfigKeys.ApiKey);

        // Fail closed before any call: a key must positively belong to the environment of the mode, so a live key is never sent
        // to the sandbox, a sandbox key never to live and a key of unknown origin never anywhere. The message never carries the key.
        if (!PaddleApiKeys.Suits(mode, apiKey))
        {
            throw new InvalidOperationException($"Paddle: the '{PaddleConfigKeys.ApiKey}' setting does not match the '{PaddleConfigKeys.Mode}' setting ({mode}): a sandbox key starts with pdl_sdbx_ and a live key with pdl_live_.");
        }

        return new PaddleApiClient(_http, new PaddleClientOptions(mode, apiKey), _logger);
    }

    /// <summary>Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something other than <c>sandbox</c> or <c>live</c>.</exception>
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
            _ => throw new InvalidOperationException($"Paddle: the 'mode' setting must be '{SandboxModeName}' or '{LiveModeName}'."),
        };
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to US dollars.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">The setting names a currency this plugin does not charge in.</exception>
    private PaddleCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(PaddleConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return PaddleCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Paddle: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>Reads the <c>tax_category</c> setting, defaulting to Paddle's standard category.</summary>
    /// <returns>The tax category.</returns>
    /// <exception cref="InvalidOperationException">The setting holds a word that is not a known tax category.</exception>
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
