namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support.Enums;

/// <summary>The ways a Paddle delivery can fail to be signed by the destination's secret. Values start at 1.</summary>
public enum DeliveryFault
{
    /// <summary>The delivery carries no signature header.</summary>
    Missing = 1,

    /// <summary>The signature is made with another secret.</summary>
    Wrong = 2,

    /// <summary>The signature is made with the right secret but is older than the tolerance.</summary>
    Stale = 3,
}
