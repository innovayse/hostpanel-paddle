namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Exceptions.Enums;

/// <summary>Why a call to Paddle failed, so a caller can tell a refusal from an outage, an unreadable answer, a refund that did not happen and a cancel that did not happen. Values start at 1.</summary>
internal enum PaddleFailureKind
{
    /// <summary>The call got no usable response: a timeout or a broken connection.</summary>
    Transport = 1,

    /// <summary>Paddle answered with a failure status.</summary>
    Refused = 2,

    /// <summary>Paddle answered that it does not know the resource, so the call can never succeed as asked.</summary>
    NotFound = 6,

    /// <summary>Paddle answered with success, but the answer is not the JSON the call promises.</summary>
    UnreadableAnswer = 3,

    /// <summary>The refund list holds more entries than one page, so it is incomplete and a retried refund cannot be told from a new one.</summary>
    IncompleteRefundList = 4,

    /// <summary>Paddle accepted the refund call, but the adjustment it created is rejected, reversed or in a state this plugin does not know, so no money goes back.</summary>
    RefundNotDone = 5,

    /// <summary>Paddle accepted the cancel call, but the transaction it answers is not canceled, so it can still be paid.</summary>
    NotCanceled = 7,
}
