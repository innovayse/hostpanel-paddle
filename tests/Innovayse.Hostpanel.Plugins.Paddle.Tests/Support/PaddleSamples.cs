namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>JSON documents shaped like Paddle's answers, built from the field names of its Transactions and Adjustments APIs.</summary>
internal static class PaddleSamples
{
    /// <summary>The transaction id used by the samples.</summary>
    public const string TransactionId = "txn_01h8bxpvx398a7zbawb5f2z0td";

    /// <summary>The line item id used by the samples.</summary>
    public const string LineItemId = "txnitm_01h8bxpvx398a7zbawb5f2z0aa";

    /// <summary>The adjustment id used by the samples.</summary>
    public const string AdjustmentId = "adj_01h8cdfhx7zbawb5f2z0tc1111";

    /// <summary>The path of the sample transaction.</summary>
    public const string TransactionPath = "/transactions/" + TransactionId;

    /// <summary>The checkout address of the sample transaction, as Paddle writes it.</summary>
    public const string CheckoutUrl = "https://pay.paddle.io/hsc_01hv_abc?_ptxn=" + TransactionId;

    /// <summary>Builds the answer to creating a transaction.</summary>
    /// <param name="checkoutUrl">The checkout address, or <see langword="null"/> for none.</param>
    /// <returns>The JSON.</returns>
    public static string Created(string? checkoutUrl = CheckoutUrl)
    {
        var checkout = checkoutUrl is null ? "null" : $$$"""{"url":"{{{checkoutUrl}}}"}""";
        return $$$"""
            {"data":{"id":"{{{TransactionId}}}","status":"ready","currency_code":"USD","checkout":{{{checkout}}},
              "details":{"totals":{"total":"1050","currency_code":"USD"},"line_items":[{"id":"{{{LineItemId}}}"}]}},
             "meta":{"request_id":"req-1"}}
            """;
    }

    /// <summary>Builds a transaction in a given state.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="total">The total as text of the lowest denomination.</param>
    /// <param name="currency">The alphabetic currency code.</param>
    /// <returns>The JSON.</returns>
    public static string Transaction(string status, string total = "1050", string currency = "USD")
    {
        return $$$"""
            {"data":{"id":"{{{TransactionId}}}","status":"{{{status}}}","currency_code":"{{{currency}}}",
              "details":{"totals":{"total":"{{{total}}}","currency_code":"{{{currency}}}"},"line_items":[{"id":"{{{LineItemId}}}"}]}},
             "meta":{"request_id":"req-2"}}
            """;
    }

    /// <summary>Builds one adjustment object.</summary>
    /// <param name="id">The adjustment id.</param>
    /// <param name="status">The status word.</param>
    /// <param name="total">The adjusted total.</param>
    /// <returns>The JSON object.</returns>
    public static string AdjustmentObject(string id = AdjustmentId, string status = "pending_approval", string total = "400")
    {
        return $$$"""{"id":"{{{id}}}","action":"refund","status":"{{{status}}}","transaction_id":"{{{TransactionId}}}","totals":{"total":"{{{total}}}","currency_code":"USD"}}""";
    }

    /// <summary>Builds the answer to creating an adjustment.</summary>
    /// <param name="status">The status word.</param>
    /// <returns>The JSON.</returns>
    public static string Adjustment(string status = "pending_approval")
    {
        return $$$"""{"data":{{{AdjustmentObject(status: status)}}},"meta":{"request_id":"req-3"}}""";
    }

    /// <summary>Builds the answer to listing adjustments.</summary>
    /// <param name="hasMore">Whether Paddle says more entries exist than the page holds.</param>
    /// <param name="objects">The adjustment objects, oldest first.</param>
    /// <returns>The JSON.</returns>
    public static string AdjustmentList(bool hasMore, params string[] objects)
    {
        var more = hasMore ? "true" : "false";
        var data = string.Join(",", objects);
        return "{\"data\":[" + data + "],\"meta\":{\"request_id\":\"req-4\",\"pagination\":{\"per_page\":200,\"has_more\":" + more + "}}}";
    }

    /// <summary>Builds a Paddle error body.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="requestId">The request id.</param>
    /// <returns>The JSON, including a detail the plugin must not repeat.</returns>
    public static string Error(string code, string requestId = "req-err")
    {
        return $$$"""{"error":{"type":"request_error","code":"{{{code}}}","detail":"SECRET-DETAIL-THAT-MUST-NOT-LEAK","documentation_url":"https://developer.paddle.com"},"meta":{"request_id":"{{{requestId}}}"}}""";
    }
}
