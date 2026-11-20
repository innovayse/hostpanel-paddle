using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Infrastructure;

/// <summary>The JSON bodies this plugin sends to Paddle.</summary>
public sealed class PaddleRequestsTests
{
    /// <summary>The currency every body is built in.</summary>
    private static readonly PaddleCurrency Usd = new("USD", "840");

    /// <summary>A typical instruction: 10.50 for invoice 1001.</summary>
    private static readonly PaymentInstruction Instruction = new("1001", 1050, "https://panel.example.com/return", "Hosting plan", "en");

    /// <summary>Builds the transaction body and parses it.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="customerId">The customer id, or <see langword="null"/>.</param>
    /// <returns>The parsed body; the caller disposes it.</returns>
    private static JsonDocument Transaction(PaymentInstruction instruction, string? customerId = null)
    {
        return JsonDocument.Parse(PaddleRequests.CreateTransaction(instruction, Usd, PaddleTaxCategory.Standard, customerId));
    }

    /// <summary>A transaction for an anonymous payer carries no customer id.</summary>
    [Fact]
    public void CreateTransaction_WithoutACustomer_CarriesNoCustomerId()
    {
        using var body = Transaction(Instruction);

        Assert.False(body.RootElement.TryGetProperty("customer_id", out _));
    }

    /// <summary>A transaction for a known payer names the customer.</summary>
    [Fact]
    public void CreateTransaction_WithACustomer_NamesIt()
    {
        using var body = Transaction(Instruction, "ctm_01h8bxpvx398a7zbawb5f2z0td");

        Assert.Equal("ctm_01h8bxpvx398a7zbawb5f2z0td", body.RootElement.GetProperty("customer_id").GetString());
    }

    /// <summary>The e-mail address of the instruction is never put in the transaction body: the customer id stands for it.</summary>
    [Fact]
    public void CreateTransaction_NeverCarriesThePayerEmail()
    {
        var text = PaddleRequests.CreateTransaction(
            Instruction with { PayerEmail = "payer@example.com" }, Usd, PaddleTaxCategory.Standard, "ctm_1");

        Assert.DoesNotContain("payer@example.com", text, StringComparison.Ordinal);
    }

    /// <summary>The product and price names are cut at Paddle's limit, and a description that is too long is cut too.</summary>
    [Fact]
    public void CreateTransaction_CutsLongTexts()
    {
        using var body = Transaction(Instruction with { OrderNumber = new string('9', 400), Description = new string('d', 900) });

        var price = body.RootElement.GetProperty("items")[0].GetProperty("price");
        Assert.Equal(150, price.GetProperty("name").GetString()!.Length);
        Assert.Equal(500, price.GetProperty("description").GetString()!.Length);
        Assert.Equal(150, price.GetProperty("product").GetProperty("name").GetString()!.Length);
    }

    /// <summary>An instruction without a description uses the name of the invoice as the description.</summary>
    /// <param name="description">A missing or blank description.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void CreateTransaction_WithoutADescription_UsesTheInvoiceName(string? description)
    {
        using var body = Transaction(Instruction with { Description = description });

        var price = body.RootElement.GetProperty("items")[0].GetProperty("price");
        Assert.Equal("Invoice 1001", price.GetProperty("description").GetString());
        Assert.Equal("Invoice 1001", price.GetProperty("name").GetString());
    }

    /// <summary>The customer body carries the e-mail address and nothing else.</summary>
    [Fact]
    public void CreateCustomer_CarriesOnlyTheEmail()
    {
        using var body = JsonDocument.Parse(PaddleRequests.CreateCustomer("payer@example.com"));

        var property = Assert.Single(body.RootElement.EnumerateObject());
        Assert.Equal("email", property.Name);
        Assert.Equal("payer@example.com", property.Value.GetString());
    }

    /// <summary>The cancel body carries the status and nothing else, as Paddle requires.</summary>
    [Fact]
    public void CancelTransaction_CarriesOnlyTheStatus()
    {
        using var body = JsonDocument.Parse(PaddleRequests.CancelTransaction());

        var property = Assert.Single(body.RootElement.EnumerateObject());
        Assert.Equal("status", property.Name);
        Assert.Equal("canceled", property.Value.GetString());
    }

    /// <summary>The refund body is a partial refund of one line item with the reason.</summary>
    [Fact]
    public void Refund_IsAPartialRefundOfOneLineItem()
    {
        using var body = JsonDocument.Parse(PaddleRequests.Refund("txn_1", "txnitm_1", 400, "why"));

        var root = body.RootElement;
        Assert.Equal("refund", root.GetProperty("action").GetString());
        Assert.Equal("partial", root.GetProperty("type").GetString());
        Assert.Equal("why", root.GetProperty("reason").GetString());
        Assert.Equal("txn_1", root.GetProperty("transaction_id").GetString());
        var item = Assert.Single(root.GetProperty("items").EnumerateArray());
        Assert.Equal("txnitm_1", item.GetProperty("item_id").GetString());
        Assert.Equal("400", item.GetProperty("amount").GetString());
    }
}
