namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// The status of an adjustment, the object Paddle uses for a refund (<c>pending_approval</c>, <c>approved</c>,
/// <c>rejected</c>, <c>reversed</c>). Read with <see cref="PaddleWire.Parse{TEnum}"/>. Values start at 1.
/// </summary>
internal enum PaddleAdjustmentStatus
{
    /// <summary>A status this plugin does not know; treated as a refund that did not happen.</summary>
    Unknown = 1,

    /// <summary>The refund waits for Paddle's approval; it is accepted and will move money back when approved.</summary>
    PendingApproval = 2,

    /// <summary>Paddle approved the refund.</summary>
    Approved = 3,

    /// <summary>Paddle rejected the refund; no money moves.</summary>
    Rejected = 4,

    /// <summary>The adjustment was reversed; the money did not go back.</summary>
    Reversed = 5,
}
