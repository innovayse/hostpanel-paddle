using System.Text;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;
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
/// transaction when the host asks for the status, and refunds through adjustments on request. It also answers the Paddle
/// webhook the host forwards to the callback route declared in <c>plugin.json</c> (<see cref="IPluginEndpoints"/>): it
/// verifies the signature and acknowledges the delivery. It does not implement <see cref="IPaymentCancelPlugin"/>: an
/// unpaid transaction needs no call and lapses on Paddle's side.
/// Configured from the admin Integrations page through the <c>integration:paddle:*</c> settings.
/// </summary>
public sealed class PaddlePaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "paddle";

    /// <summary>The callback path declared in <c>plugin.json</c> under <c>api.callbacks</c>; the host serves it at <c>/api/plugins/paddle/callback/webhook</c>.</summary>
    public const string WebhookRoute = "/webhook";

    /// <summary>The currency used until an administrator picks another, so a fresh install charges nothing unexpected.</summary>
    private const string DefaultCurrency = "USD";

    /// <summary>The <c>mode</c> setting value that selects Paddle's sandbox.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects Paddle's live environment.</summary>
    private const string LiveModeName = "live";

    /// <summary>The HTTP status Paddle answers for a transaction it does not know.</summary>
    private const int NotFoundStatus = 404;

    /// <summary>The media type of every webhook answer: Paddle reads only the status.</summary>
    private const string TextPlain = "text/plain; charset=utf-8";

    /// <summary>The acknowledgement body of an accepted delivery.</summary>
    private const string Acknowledged = "OK";

    /// <summary>The body of a delivery whose signature did not verify; it names nothing about why, so it teaches a forger nothing.</summary>
    private const string Refused = "Invalid signature";

    /// <summary>The body answered when the plugin has no webhook secret and so can verify nothing.</summary>
    private const string NotConfigured = "Webhook is not configured";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<PaddlePaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Paddle.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the age of a webhook signature is judged by.</summary>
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
    /// Test seam: initializes the gateway with an explicit HTTP client and clock. Internal on purpose, so the activator only
    /// ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Paddle calls.</param>
    /// <param name="time">The clock.</param>
    internal PaddlePaymentGateway(
        IConfiguration configuration,
        ILogger<PaddlePaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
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

        var status = PaddleTransactionStatusMapper.Map(transaction, gatewayOrderId, ConfiguredCurrency());
        if (status.State != GatewayPaymentState.Paid && PaddleTransactionStatusMapper.IsPaidStatus(transaction))
        {
            _logger.LogWarning(
                "Paddle reports transaction {TransactionId} as paid, but the answer does not match the request or carries no usable amount, so it is kept pending",
                gatewayOrderId);
        }

        return status;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id and no recorded total, so it cannot tell a retry from a new refund and always
    /// makes one, under a fresh reference. The host calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return await RefundCoreAsync(
            new RefundInstruction(gatewayOrderId, amountMinor, Guid.NewGuid().ToString("N"), AlreadyRefundedMinor: 0), false, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Paddle has no idempotency key for an adjustment. The host's <see cref="RefundInstruction.RefundId"/> is written into
    /// the adjustment's reason, and a retry finds its own adjustment by it and answers that instead of making a second one.
    /// Only when no adjustment carries the id does the total Paddle reports decide: <see cref="RefundInstruction.AlreadyRefundedMinor"/>
    /// plus this amount already covered means the refund happened.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundCoreAsync(instruction, true, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Verifies the <c>Paddle-Signature</c> locally over the raw body bytes and acknowledges the delivery with the plain text
    /// answer Paddle waits for: 200 for a delivery that verified, 400 for one that did not. The SDK gives a callback no way
    /// to settle a payment, so nothing in the event is used: payments settle through <see cref="GetStatusAsync"/>, which the
    /// host's reconciliation polls and which always reads Paddle's own state. The endpoint exists so that Paddle sees a
    /// healthy destination and a forged request is refused.
    /// </remarks>
    public Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != WebhookRoute)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return Task.FromResult(PluginReply.Problem(404, "route_not_found"));
        }

        var secret = GetConfig(PaddleConfigKeys.WebhookSecret);
        if (string.IsNullOrWhiteSpace(secret))
        {
            _logger.LogWarning("A Paddle webhook arrived but webhook_secret is not set, so it cannot be verified");
            return Task.FromResult(Text(400, NotConfigured));
        }

        var delivery = PaddleWebhookDelivery.FromHeaders(FirstValues(call.Headers), call.Body);
        if (!PaddleSignature.Verify(secret, delivery, _time.GetUtcNow()))
        {
            _logger.LogWarning("A Paddle webhook delivery failed signature verification and was ignored");
            return Task.FromResult(Text(400, Refused));
        }

        return Task.FromResult(Text(200, Acknowledged));
    }

    /// <summary>Refunds a paid transaction.</summary>
    /// <param name="instruction">The transaction, the amount, the host's refund id and the total the host recorded before this refund.</param>
    /// <param name="checkForEarlier">Whether to look for a refund that already carries this refund id or covers it, which is true for a call that can be a retry.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Paddle adjustment id; the same one on a retry of a refund that happened.</returns>
    /// <exception cref="ArgumentException">The transaction id is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The transaction holds no paid amount that can be refunded.</exception>
    /// <exception cref="PaddleApiException">Paddle refused the refund or could not be reached, or the refund did not happen.</exception>
    private async Task<string> RefundCoreAsync(RefundInstruction instruction, bool checkForEarlier, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);
        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(instruction), instruction.AmountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var transaction = await client.GetTransactionAsync(instruction.GatewayOrderId, ct);
        if (!PaddleTransactionStatusMapper.IsPaidStatus(transaction) || string.IsNullOrEmpty(transaction.LineItemId))
        {
            throw new InvalidOperationException("Paddle: the transaction has no paid amount that can be refunded.");
        }

        if (checkForEarlier)
        {
            var earlier = PaddleRefundLedger.FindEarlier(
                await client.ListRefundsAsync(instruction.GatewayOrderId, ct),
                instruction.RefundId,
                instruction.AlreadyRefundedMinor,
                instruction.AmountMinor);
            if (earlier?.Id is { Length: > 0 } earlierId)
            {
                return earlierId;
            }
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
                "Paddle refund of transaction {TransactionId} ended with status {Status}", instruction.GatewayOrderId, adjustment.Status);
            throw new PaddleApiException("create refund", PaddleApiException.TransportFailure, null, null);
        }

        return adjustment.Id;
    }

    /// <summary>Reduces the forwarded headers to one value per name, the way a delivery is read.</summary>
    /// <param name="headers">The headers the host forwarded; a repeated name keeps its values in order.</param>
    /// <returns>The first value of each header, matched without regard to the case of the name.</returns>
    private static Dictionary<string, string> FirstValues(IReadOnlyDictionary<string, IReadOnlyList<string>> headers)
    {
        var first = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in headers)
        {
            if (values.Count > 0)
            {
                first.TryAdd(name, values[0]);
            }
        }

        return first;
    }

    /// <summary>Builds a plain text answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The text.</param>
    /// <returns>The raw reply.</returns>
    private static PluginReply Text(int status, string body)
    {
        return PluginReply.Raw(status, Encoding.UTF8.GetBytes(body), TextPlain);
    }

    /// <summary>Gets the low-level client for the plugin's current settings.</summary>
    /// <returns>A configured <see cref="IPaddleApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The API key is missing, the mode is not understood, or the key belongs to the other environment.</exception>
    private IPaddleApi CreateClient()
    {
        var mode = ConfiguredMode();
        var apiKey = Require(PaddleConfigKeys.ApiKey);

        // Fail closed before any call: a sandbox key sent to live, or a live key sent to the sandbox, means a wrong setting.
        // The message names the mode and never the key.
        if (!PaddleApiKeys.Suits(mode, apiKey))
        {
            throw new InvalidOperationException($"Paddle: the '{PaddleConfigKeys.ApiKey}' setting belongs to the other environment than the '{PaddleConfigKeys.Mode}' setting ({mode}).");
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
