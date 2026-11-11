namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;

/// <summary>The webhook event types this plugin understands; subscribe the notification destination to these.</summary>
internal static class PaddleWebhookEventTypes
{
    /// <summary>The payment was received.</summary>
    public const string TransactionPaid = "transaction.paid";

    /// <summary>The payment was received and the transaction is fully processed.</summary>
    public const string TransactionCompleted = "transaction.completed";

    /// <summary>The transaction was canceled.</summary>
    public const string TransactionCanceled = "transaction.canceled";

    /// <summary>The payment is overdue.</summary>
    public const string TransactionPastDue = "transaction.past_due";

    /// <summary>A payment attempt failed; the payer may try again.</summary>
    public const string TransactionPaymentFailed = "transaction.payment_failed";

    /// <summary>An adjustment (a refund) was created.</summary>
    public const string AdjustmentCreated = "adjustment.created";

    /// <summary>An adjustment (a refund) changed, for example it was approved or rejected.</summary>
    public const string AdjustmentUpdated = "adjustment.updated";

    /// <summary>Tells whether an event type is one of the types this plugin understands.</summary>
    /// <param name="eventType">The event type of a delivery.</param>
    /// <returns><see langword="true"/> for a transaction or adjustment event listed above.</returns>
    public static bool IsKnown(string eventType)
    {
        return eventType is TransactionPaid or TransactionCompleted or TransactionCanceled or TransactionPastDue
            or TransactionPaymentFailed or AdjustmentCreated or AdjustmentUpdated;
    }

    /// <summary>Tells whether an event is about an adjustment, whose payload names the transaction in <c>transaction_id</c>.</summary>
    /// <param name="eventType">The event type of a delivery.</param>
    /// <returns><see langword="true"/> for an adjustment event.</returns>
    public static bool IsAdjustment(string eventType)
    {
        return eventType is AdjustmentCreated or AdjustmentUpdated;
    }
}
