using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Paddle.</summary>
internal static class PaddleRequests
{
    /// <summary>The collection mode of a transaction the payer pays at once on the checkout, with no invoice sent later.</summary>
    private const string AutomaticCollection = "automatic";

    /// <summary>
    /// The tax mode of the price: the amount already includes tax, so the payer pays exactly the amount of the invoice and
    /// Paddle works the tax out of it.
    /// </summary>
    private const string TaxInclusive = "internal";

    /// <summary>The only quantity of the item: an invoice is one thing, so the price allows exactly one and the item asks for one.</summary>
    private const int SingleQuantity = 1;

    /// <summary>The adjustment type that covers part of a transaction or of one of its items.</summary>
    private const string PartialType = "partial";

    /// <summary>The status word that cancels a transaction.</summary>
    private const string CanceledStatus = "canceled";

    /// <summary>The prefix of the name given to the product Paddle creates for an invoice.</summary>
    private const string InvoiceNamePrefix = "Invoice ";

    /// <summary>The longest product or price name this plugin sends; a longer text is cut here, because Paddle refuses it instead of cutting it.</summary>
    private const int MaxNameLength = 150;

    /// <summary>The longest product or price description this plugin sends; a longer text is cut here, because Paddle refuses it instead of cutting it.</summary>
    private const int MaxDescriptionLength = 500;

    /// <summary>
    /// Builds the create-transaction body: one item with a price and a product that exist only for this transaction (not in
    /// the catalog), quantity one, charged in the configured currency and tax-inclusive.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="taxCategory">The tax category of the product.</param>
    /// <param name="customerId">The Paddle customer the transaction belongs to, or <see langword="null"/> for an anonymous payer who gives the e-mail address on the checkout.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateTransaction(
        PaymentInstruction instruction, PaddleCurrency currency, PaddleTaxCategory taxCategory, string? customerId)
    {
        var name = Truncate(InvoiceNamePrefix + instruction.OrderNumber, MaxNameLength);
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? name
            : Truncate(instruction.Description, MaxDescriptionLength);

        var product = new JsonObject
        {
            ["name"] = name,
            ["description"] = description,
            ["tax_category"] = PaddleTaxCategories.ToWire(taxCategory),
        };
        var price = new JsonObject
        {
            ["name"] = name,
            ["description"] = description,
            ["tax_mode"] = TaxInclusive,
            ["quantity"] = new JsonObject { ["minimum"] = SingleQuantity, ["maximum"] = SingleQuantity },
            ["unit_price"] = new JsonObject
            {
                ["amount"] = PaddleAmounts.ToText(instruction.AmountMinor),
                ["currency_code"] = currency.Alpha,
            },
            ["product"] = product,
        };

        var body = new JsonObject
        {
            ["items"] = new JsonArray(new JsonObject { ["quantity"] = SingleQuantity, ["price"] = price }),
            ["currency_code"] = currency.Alpha,
            ["collection_mode"] = AutomaticCollection,
            ["custom_data"] = new JsonObject { ["order_number"] = instruction.OrderNumber },
        };
        if (customerId is not null)
        {
            body["customer_id"] = customerId;
        }

        return body.ToJsonString();
    }

    /// <summary>Builds the create-customer body. The e-mail address is personal data: it goes to Paddle only and is never logged.</summary>
    /// <param name="email">The payer's e-mail address.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateCustomer(string email)
    {
        return new JsonObject { ["email"] = email }.ToJsonString();
    }

    /// <summary>Builds the body that cancels a transaction; Paddle takes nothing else with it.</summary>
    /// <returns>The JSON body.</returns>
    public static string CancelTransaction()
    {
        return new JsonObject { ["status"] = CanceledStatus }.ToJsonString();
    }

    /// <summary>Builds the body of a partial refund of one line item.</summary>
    /// <param name="transactionId">The Paddle transaction id.</param>
    /// <param name="lineItemId">The id of the transaction's line item.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="reason">The reason to record on the adjustment, which carries the host refund id.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(string transactionId, string lineItemId, long amountMinor, string reason)
    {
        var item = new JsonObject
        {
            ["item_id"] = lineItemId,
            ["type"] = PartialType,
            ["amount"] = PaddleAmounts.ToText(amountMinor),
        };
        var body = new JsonObject
        {
            ["action"] = PaddleAdjustmentActions.Refund,
            ["type"] = PartialType,
            ["reason"] = reason,
            ["transaction_id"] = transactionId,
            ["items"] = new JsonArray(item),
        };
        return body.ToJsonString();
    }

    /// <summary>Cuts a text to a length limit.</summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The longest allowed length.</param>
    /// <returns>The text, shortened when needed.</returns>
    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
