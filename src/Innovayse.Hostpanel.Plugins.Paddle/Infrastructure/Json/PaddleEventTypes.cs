namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Json;

/// <summary>
/// The Paddle notification event types the plugin acts on, as Paddle writes them; any other type is ignored.
/// </summary>
internal static class PaddleEventTypes
{
    /// <summary>A transaction was completed.</summary>
    public const string TransactionCompleted = "transaction.completed";

    /// <summary>A transaction was paid.</summary>
    public const string TransactionPaid = "transaction.paid";

    /// <summary>A payment of a transaction failed.</summary>
    public const string TransactionPaymentFailed = "transaction.payment_failed";

    /// <summary>A transaction was canceled.</summary>
    public const string TransactionCanceled = "transaction.canceled";

    /// <summary>An adjustment, the object of a refund, changed.</summary>
    public const string AdjustmentUpdated = "adjustment.updated";
}
