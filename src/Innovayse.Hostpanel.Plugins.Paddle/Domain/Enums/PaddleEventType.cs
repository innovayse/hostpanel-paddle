namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// The Paddle notification events this plugin acts on. A transaction event names the transaction in <c>data.id</c>, an
/// adjustment event names it in <c>data.transaction_id</c>. Values start at 1.
/// </summary>
internal enum PaddleEventType
{
    /// <summary>An event type this plugin does not act on.</summary>
    Unknown = 1,

    /// <summary>A transaction was completed (<c>transaction.completed</c>).</summary>
    TransactionCompleted = 2,

    /// <summary>A transaction was paid (<c>transaction.paid</c>).</summary>
    TransactionPaid = 3,

    /// <summary>A payment of a transaction failed (<c>transaction.payment_failed</c>).</summary>
    TransactionPaymentFailed = 4,

    /// <summary>A transaction was canceled (<c>transaction.canceled</c>).</summary>
    TransactionCanceled = 5,

    /// <summary>An adjustment, the object of a refund, changed (<c>adjustment.updated</c>).</summary>
    AdjustmentUpdated = 6,
}
