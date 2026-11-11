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
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Webhooks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application;

/// <summary>
/// Paddle payment gateway plugin (Paddle Billing). A payment is a Paddle transaction for one invoice amount that is not in
/// the product catalog; the payer is sent to the checkout address Paddle returns and pays there. Paddle is the merchant of
/// record: it sells to the payer, calculates and collects the tax and pays the merchant out. The plugin reads the
/// transaction when the host asks for the status, and refunds through adjustments on request. It also answers the Paddle
/// webhook the host forwards to the callback route declared in <c>plugin.json</c> (<see cref="IPluginEndpoints"/>). It does
/// not implement <see cref="IPaymentCancelPlugin"/>: an unpaid transaction needs no call and lapses on Paddle's side.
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

    /// <summary>The prefix of the store key under which a seen event is recorded.</summary>
    private const string EventKeyPrefix = "paddle:event:";

    /// <summary>The longest event id recorded: the store key, with its prefix, must stay within the store's 200 characters.</summary>
    private const int MaxEventIdLength = 150;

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
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var transaction = await CreateClient().CreateTransactionAsync(instruction, ConfiguredCurrency(), ConfiguredTaxCategory(), ct);

        // The payer is sent to the address Paddle names; it must be https and open this very transaction.
        if (string.IsNullOrEmpty(transaction.Id) || !PaddleCheckoutUrls.Opens(transaction.CheckoutUrl, transaction.Id))
        {
            throw new PaddleApiException("create transaction", PaddleApiException.TransportFailure, null, null);
        }

        return new PaymentSession(transaction.Id, transaction.CheckoutUrl!);
    }

    /// <inheritdoc/>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        try
        {
            return PaddleTransactionStatusMapper.Map(await CreateClient().GetTransactionAsync(gatewayOrderId, ct));
        }
        catch (PaddleApiException ex) when (ex.HttpStatus == NotFoundStatus)
        {
            // The session is unknown to Paddle: treated as declined, like a session that never completed.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, ex.ErrorCode);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id and no recorded total, so it cannot tell a retry from a new refund and always
    /// makes one. The host calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return await RefundCoreAsync(gatewayOrderId, amountMinor, null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Paddle has no idempotency key for an adjustment, so a retry is recognised by the total Paddle reports:
    /// <see cref="RefundInstruction.AlreadyRefundedMinor"/> plus this amount already covered by the refunds Paddle holds
    /// means the refund happened, and the earlier adjustment is answered instead of a second one being made.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundCoreAsync(instruction.GatewayOrderId, instruction.AmountMinor, instruction.AlreadyRefundedMinor, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Verifies the <c>Paddle-Signature</c> locally, drops an event already seen and answers the plain text acknowledgement
    /// Paddle waits for: 200 for an accepted or repeated delivery, 400 for one whose signature did not verify. The SDK
    /// gives a callback no way to settle a payment, so the event never decides a payment's state: payments settle through
    /// <see cref="GetStatusAsync"/>, which the host's reconciliation polls and which always reads Paddle's own state.
    /// </remarks>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != WebhookRoute)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return PluginReply.Problem(404, "route_not_found");
        }

        var secret = GetConfig(PaddleConfigKeys.WebhookSecret);
        if (string.IsNullOrWhiteSpace(secret))
        {
            _logger.LogWarning("A Paddle webhook arrived but webhook_secret is not set, so it cannot be verified");
            return Text(400, NotConfigured);
        }

        var delivery = PaddleWebhookDelivery.FromHeaders(FirstValues(call.Headers), Encoding.UTF8.GetString(call.Body.Span));
        if (!PaddleSignature.Verify(secret, delivery, _time.GetUtcNow()))
        {
            _logger.LogWarning("A Paddle webhook delivery failed signature verification and was ignored");
            return Text(400, Refused);
        }

        // An event the plugin does not act on, or one without a usable id, is acknowledged and dropped: a non 2xx answer
        // would only make Paddle send it again.
        var webhookEvent = PaddleWebhookEventParser.Parse(delivery.Body);
        if (webhookEvent?.Id is not { Length: > 0 and <= MaxEventIdLength } eventId
            || !PaddleWebhookEventTypes.IsKnown(webhookEvent.EventType)
            || !eventId.All(IsStoreKeyCharacter))
        {
            return Text(200, Acknowledged);
        }

        var key = EventKeyPrefix + eventId;
        if (await call.Store.GetAsync(key, ct) is not null)
        {
            _logger.LogInformation("Paddle event {EventId} was delivered again and is ignored", eventId);
            return Text(200, Acknowledged);
        }

        // Written only after the signature verified, so an unsigned request can never fill the plugin's store quota. The
        // store has no compare and set, so two simultaneous deliveries may both pass the read; nothing here changes a
        // payment, so the worst case is one extra log line.
        await call.Store.SetAsync(key, $"{webhookEvent.EventType};{webhookEvent.State};{webhookEvent.GatewayOrderId}", ct);
        _logger.LogInformation(
            "Paddle event {EventId} verified: {EventType} implies {State} for transaction {TransactionId}",
            eventId, webhookEvent.EventType, webhookEvent.State, webhookEvent.GatewayOrderId);
        return Text(200, Acknowledged);
    }

    /// <summary>Refunds a paid transaction.</summary>
    /// <param name="gatewayOrderId">The Paddle transaction id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund, or <see langword="null"/> when the caller cannot say and no retry check is made.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Paddle adjustment id; the same one on a retry of a refund that happened.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The transaction holds no paid amount that can be refunded.</exception>
    /// <exception cref="PaddleApiException">Paddle refused the refund or could not be reached, or the refund did not happen.</exception>
    private async Task<string> RefundCoreAsync(string gatewayOrderId, long amountMinor, long? alreadyRefundedMinor, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "A refund amount must be positive.");
        }

        var client = CreateClient();
        var transaction = await client.GetTransactionAsync(gatewayOrderId, ct);
        if (!PaddleTransactionStatusMapper.IsRefundable(transaction) || string.IsNullOrEmpty(transaction.LineItemId))
        {
            throw new InvalidOperationException("Paddle: the transaction has no paid amount that can be refunded.");
        }

        if (alreadyRefundedMinor is { } recorded)
        {
            var earlier = PaddleRefundLedger.FindEarlier(await client.ListRefundsAsync(gatewayOrderId, ct), recorded, amountMinor);
            if (earlier?.Id is { Length: > 0 } earlierId)
            {
                return earlierId;
            }
        }

        // Paddle itself refuses a refund beyond what was paid, so a repeated call cannot over-refund the transaction.
        var adjustment = await client.CreateRefundAsync(gatewayOrderId, transaction.LineItemId, amountMinor, ct);
        if (string.IsNullOrEmpty(adjustment.Id) || !PaddleRefundLedger.Counts(adjustment))
        {
            _logger.LogWarning("Paddle refund of transaction {TransactionId} ended with status {Status}", gatewayOrderId, adjustment.Status);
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

    /// <summary>Tells whether a character may appear in a plugin store key.</summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> for an ASCII letter or digit, or <c>.</c>, <c>-</c>, <c>_</c> or <c>:</c>.</returns>
    private static bool IsStoreKeyCharacter(char c)
    {
        return char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':';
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
    /// <exception cref="InvalidOperationException">The API key is missing or the mode is not understood.</exception>
    private IPaddleApi CreateClient()
    {
        return new PaddleApiClient(_http, new PaddleClientOptions(ConfiguredMode(), Require(PaddleConfigKeys.ApiKey)), _logger);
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
