using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Application;

/// <summary>Starting a payment: the transaction that is created and the address the payer is sent to.</summary>
public sealed class PaddleCreatePaymentTests
{
    /// <summary>A typical instruction: 10.50 for invoice 1001.</summary>
    private static readonly PaymentInstruction Instruction = new("1001", 1050, "https://panel.example.com/return", "Hosting plan", "en");

    /// <summary>The transaction is created with one non-catalog item, the exact amount, the currency and the API key, and the payer is sent to Paddle's checkout address.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_CreatesANonCatalogTransactionAndReturnsTheCheckoutAddress()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(PaddleSamples.TransactionId, session.GatewayOrderId);
        Assert.Equal(PaddleSamples.CheckoutUrl, session.RedirectUrl);
        var sent = harness.Handler.Requests.Single();
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
        Assert.Equal("1", sent.Headers["Paddle-Version"]);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal("USD", root.GetProperty("currency_code").GetString());
        Assert.Equal("automatic", root.GetProperty("collection_mode").GetString());
        Assert.Equal("1001", root.GetProperty("custom_data").GetProperty("order_number").GetString());
        var item = Assert.Single(root.GetProperty("items").EnumerateArray());
        Assert.Equal(1, item.GetProperty("quantity").GetInt32());
        var price = item.GetProperty("price");
        Assert.False(price.TryGetProperty("product_id", out _));
        Assert.Equal("1050", price.GetProperty("unit_price").GetProperty("amount").GetString());
        Assert.Equal("USD", price.GetProperty("unit_price").GetProperty("currency_code").GetString());
        Assert.Equal("internal", price.GetProperty("tax_mode").GetString());
        Assert.Equal("Hosting plan", price.GetProperty("description").GetString());
        Assert.Equal("standard", price.GetProperty("product").GetProperty("tax_category").GetString());
    }

    /// <summary>The tax category setting reaches the product, and the currency setting reaches the amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UsesTheConfiguredTaxCategoryAndCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [PaddleConfigKeys.TaxCategory] = "website-hosting",
            [PaddleConfigKeys.Currency] = "JPY",
        });
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var price = body.RootElement.GetProperty("items")[0].GetProperty("price");
        Assert.Equal("website-hosting", price.GetProperty("product").GetProperty("tax_category").GetString());
        Assert.Equal("JPY", price.GetProperty("unit_price").GetProperty("currency_code").GetString());
        Assert.Equal("1050", price.GetProperty("unit_price").GetProperty("amount").GetString());
    }

    /// <summary>The invoice currency the host sends wins over the setting.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ChargesInTheInvoiceCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.Currency] = "USD" });
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { Currency = "978" }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        Assert.Equal("EUR", body.RootElement.GetProperty("currency_code").GetString());
        var price = body.RootElement.GetProperty("items")[0].GetProperty("price");
        Assert.Equal("EUR", price.GetProperty("unit_price").GetProperty("currency_code").GetString());
    }

    /// <summary>An invoice currency Paddle does not take is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnUnsupportedInvoiceCurrency()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { Currency = "051" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A tax category that is not known is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnUnknownTaxCategory()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaddleConfigKeys.TaxCategory] = "gadgets" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Without a description the product is named after the invoice, because Paddle requires one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NamesTheProductAfterTheInvoiceWhenThereIsNoDescription()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = null }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var product = body.RootElement.GetProperty("items")[0].GetProperty("price").GetProperty("product");
        Assert.Equal("Invoice 1001", product.GetProperty("name").GetString());
        Assert.Equal("Invoice 1001", product.GetProperty("description").GetString());
    }

    /// <summary>A zero or negative amount is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesANonPositiveAmount()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = 0 }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A checkout address that is not https, or does not open this transaction, is never handed to the host.</summary>
    /// <param name="url">The address Paddle answered.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://pay.paddle.io/hsc_1?_ptxn=" + PaddleSamples.TransactionId)]
    [InlineData("https://pay.paddle.io/hsc_1?_ptxn=txn_other")]
    [InlineData("https://pay.paddle.io/hsc_1")]
    [InlineData(null)]
    public async Task CreatePaymentAsync_RefusesAnUnsafeCheckoutAddress(string? url)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created(url));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains("checkout address does not open the transaction", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>With no e-mail address from the host the payer stays anonymous: no customer is looked up or created and the transaction names none.</summary>
    /// <param name="email">A missing or blank address.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreatePaymentAsync_WithoutAPayerEmail_StaysAnonymous(string? email)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = email }, CancellationToken.None);

        var sent = harness.Handler.Requests.Single();
        using var body = JsonDocument.Parse(sent.Body);
        Assert.False(body.RootElement.TryGetProperty("customer_id", out _));
    }

    /// <summary>A payer Paddle already knows by e-mail address is reused: the customer is found, none is created, and the transaction names it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithAKnownPayer_ReusesTheCustomer()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, "/customers", HttpStatusCode.OK, PaddleSamples.CustomerList(PaddleSamples.CustomerId));
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = " payer@example.com " }, CancellationToken.None);

        var lookup = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Get);
        Assert.Equal("?email=payer%40example.com", lookup.Query);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, "/customers"));
        using var body = JsonDocument.Parse(harness.Handler.Requests.Single(r => r.Path == "/transactions").Body);
        Assert.Equal(PaddleSamples.CustomerId, body.RootElement.GetProperty("customer_id").GetString());
    }

    /// <summary>A payer Paddle does not know is created once with the e-mail address, and the transaction names the new customer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithANewPayer_CreatesTheCustomer()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, "/customers", HttpStatusCode.OK, PaddleSamples.CustomerList());
        harness.Handler.Reply(HttpMethod.Post, "/customers", HttpStatusCode.Created, PaddleSamples.CustomerCreated());
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.Created, PaddleSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = "payer@example.com" }, CancellationToken.None);

        using var customer = JsonDocument.Parse(harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post && r.Path == "/customers").Body);
        Assert.Equal("payer@example.com", customer.RootElement.GetProperty("email").GetString());
        using var body = JsonDocument.Parse(harness.Handler.Requests.Single(r => r.Path == "/transactions").Body);
        Assert.Equal(PaddleSamples.CustomerId, body.RootElement.GetProperty("customer_id").GetString());
    }

    /// <summary>A customer Paddle refuses is raised without the address, the key or Paddle's detail, and no transaction is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WhenTheCustomerIsRefused_RaisesWithoutThePayerData()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, "/customers", HttpStatusCode.OK, PaddleSamples.CustomerList());
        harness.Handler.Reply(HttpMethod.Post, "/customers", HttpStatusCode.BadRequest, PaddleSamples.Error("invalid_field"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = "payer@example.com" }, CancellationToken.None));

        Assert.DoesNotContain("payer@example.com", ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("payer@example.com", string.Join(" ", harness.Logger.Entries.Select(e => e.Message)), StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, "/transactions"));
    }

    /// <summary>A refusal by Paddle is raised with the code and request id only, and neither the key nor Paddle's detail leaks.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RaisesPaddleRefusalsWithoutSecretsOrDetail()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, "/transactions", HttpStatusCode.BadRequest, PaddleSamples.Error("transaction_default_checkout_url_not_set"));

        var ex = await Assert.ThrowsAsync<PaddleApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(400, ex.HttpStatus);
        Assert.Equal("transaction_default_checkout_url_not_set", ex.ErrorCode);
        Assert.Equal("req-err", ex.RequestId);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-DETAIL", ex.ToString(), StringComparison.Ordinal);
    }
}
