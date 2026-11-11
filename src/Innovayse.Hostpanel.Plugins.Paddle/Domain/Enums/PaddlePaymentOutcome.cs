namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>What a transaction read from Paddle means for the payment. Values start at 1.</summary>
internal enum PaddlePaymentOutcome
{
    /// <summary>The payment is not finished, or its status is one this plugin does not know.</summary>
    Pending = 1,

    /// <summary>The payment is paid and the answer carries what the host checks.</summary>
    Paid = 2,

    /// <summary>The payment was canceled.</summary>
    Declined = 3,

    /// <summary>Paddle calls the payment paid, but the answer is not the one asked for or carries no usable amount, so it is not trusted as a payment.</summary>
    PaidAnswerUnusable = 4,
}
