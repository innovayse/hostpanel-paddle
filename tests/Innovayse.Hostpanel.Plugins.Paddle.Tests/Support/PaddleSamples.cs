namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>JSON documents shaped like Paddle's answers, built from the field names of its Transactions and Adjustments APIs.</summary>
internal static class PaddleSamples
{
    /// <summary>The transaction id used by the samples.</summary>
    public const string TransactionId = "txn_01h8bxpvx398a7zbawb5f2z0td";

    /// <summary>The line item id used by the samples.</summary>
    public const string LineItemId = "txnitm_01h8bxpvx398a7zbawb5f2z0aa";

    /// <summary>The customer id used by the samples.</summary>
    public const string CustomerId = "ctm_01h8bxpvx398a7zbawb5f2z0cu";

    /// <summary>The adjustment id used by the samples.</summary>
    public const string AdjustmentId = "adj_01h8cdfhx7zbawb5f2z0tc1111";

    /// <summary>The reason the plugin writes for the refund id <c>refund-1</c>, which the first refund of the tests uses.</summary>
    public const string RefundReason = "Refund issued by the merchant, reference refund-1";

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

    /// <summary>Builds a transaction in a given state. A null argument leaves that member out of the answer, as Paddle may.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="total">The total as text of the lowest denomination, or <see langword="null"/> for none.</param>
    /// <param name="currency">The alphabetic currency code, or <see langword="null"/> for none.</param>
    /// <param name="id">The transaction id, or <see langword="null"/> for none.</param>
    /// <param name="payments">The JSON of the <c>payments</c> array, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON.</returns>
    public static string Transaction(
        string status, string? total = "1050", string? currency = "USD", string? id = TransactionId, string? payments = null)
    {
        var data = new List<string>();
        var totals = new List<string>();
        if (id is not null)
        {
            data.Add("\"id\":\"" + id + "\"");
        }

        data.Add("\"status\":\"" + status + "\"");
        if (currency is not null)
        {
            data.Add("\"currency_code\":\"" + currency + "\"");
        }

        if (total is not null)
        {
            totals.Add("\"total\":\"" + total + "\"");
        }

        if (currency is not null)
        {
            totals.Add("\"currency_code\":\"" + currency + "\"");
        }

        data.Add("\"details\":{\"totals\":{" + string.Join(",", totals) + "},\"line_items\":[{\"id\":\"" + LineItemId + "\"}]}");
        if (payments is not null)
        {
            data.Add("\"payments\":" + payments);
        }

        return "{\"data\":{" + string.Join(",", data) + "},\"meta\":{\"request_id\":\"req-2\"}}";
    }

    /// <summary>Builds one payment attempt object of a transaction's <c>payments</c> array.</summary>
    /// <param name="status">The attempt status word.</param>
    /// <param name="errorCode">The error code.</param>
    /// <param name="createdAt">When the attempt was made, as RFC 3339 text.</param>
    /// <returns>The JSON object.</returns>
    public static string Payment(string status, string errorCode, string createdAt)
    {
        return "{\"payment_attempt_id\":\"att-1\",\"status\":\"" + status + "\",\"error_code\":\"" + errorCode
            + "\",\"created_at\":\"" + createdAt + "\",\"amount\":\"1050\"}";
    }

    /// <summary>Builds one adjustment object.</summary>
    /// <param name="id">The adjustment id.</param>
    /// <param name="status">The status word.</param>
    /// <param name="total">The adjusted total.</param>
    /// <param name="reason">The reason recorded on the adjustment.</param>
    /// <returns>The JSON object.</returns>
    public static string AdjustmentObject(
        string id = AdjustmentId, string status = "pending_approval", string total = "400", string reason = RefundReason)
    {
        return "{\"id\":\"" + id + "\",\"action\":\"refund\",\"status\":\"" + status + "\",\"reason\":\"" + reason
            + "\",\"transaction_id\":\"" + TransactionId + "\",\"totals\":{\"total\":\"" + total + "\",\"currency_code\":\"USD\"}}";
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

    /// <summary>Builds the answer to listing customers.</summary>
    /// <param name="ids">The customer ids found; none for an address Paddle does not know.</param>
    /// <returns>The JSON.</returns>
    public static string CustomerList(params string[] ids)
    {
        var data = string.Join(",", ids.Select(id => "{\"id\":\"" + id + "\",\"status\":\"active\"}"));
        return "{\"data\":[" + data + "],\"meta\":{\"request_id\":\"req-5\",\"pagination\":{\"per_page\":50,\"has_more\":false}}}";
    }

    /// <summary>Builds the answer to creating a customer.</summary>
    /// <param name="id">The id of the new customer, or <see langword="null"/> for an answer that names none.</param>
    /// <returns>The JSON.</returns>
    public static string CustomerCreated(string? id = CustomerId)
    {
        var member = id is null ? string.Empty : "\"id\":\"" + id + "\",";
        return "{\"data\":{" + member + "\"status\":\"active\"},\"meta\":{\"request_id\":\"req-6\"}}";
    }

    /// <summary>Builds a notification about a transaction.</summary>
    /// <param name="eventType">The event type, for example <c>transaction.completed</c>.</param>
    /// <param name="transactionId">The id of the transaction in <c>data.id</c>.</param>
    /// <returns>The JSON a notification destination receives.</returns>
    public static string Notification(string eventType, string transactionId)
    {
        return $$$"""{"event_id":"evt_01h8bxpvx398a7zbawb5f2z0td","event_type":"{{{eventType}}}","data":{"id":"{{{transactionId}}}","status":"completed"}}""";
    }

    /// <summary>Builds an <c>adjustment.updated</c> notification about a refund of the sample transaction.</summary>
    /// <param name="status">The status of the adjustment.</param>
    /// <returns>The JSON a notification destination receives.</returns>
    public static string AdjustmentNotification(string status)
    {
        return $$$"""{"event_id":"evt_01h8bxpvx398a7zbawb5f2z0td","event_type":"adjustment.updated","data":{"id":"adj_01h8bxpvx398a7zbawb5f2z0td","transaction_id":"{{{TransactionId}}}","status":"{{{status}}}"}}""";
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
