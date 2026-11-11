namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// The status of a Paddle transaction (<c>draft</c>, <c>ready</c>, <c>billed</c>, <c>paid</c>, <c>completed</c>,
/// <c>canceled</c>, <c>past_due</c>). Read with <see cref="PaddleWire.Parse{TEnum}"/>. Values start at 1.
/// </summary>
internal enum PaddleTransactionStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The transaction exists and is not ready to be paid yet.</summary>
    Draft = 2,

    /// <summary>The transaction is ready: the payer can open the checkout and pay.</summary>
    Ready = 3,

    /// <summary>The transaction was billed and waits for the payment.</summary>
    Billed = 4,

    /// <summary>The payment was received; Paddle has not finished processing the transaction yet.</summary>
    Paid = 5,

    /// <summary>The payment was received and Paddle finished processing the transaction.</summary>
    Completed = 6,

    /// <summary>The transaction was canceled and can no longer be paid.</summary>
    Canceled = 7,

    /// <summary>The payment is overdue.</summary>
    PastDue = 8,
}
