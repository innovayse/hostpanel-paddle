namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// Which Paddle environment the plugin talks to, the <c>mode</c> setting. Values start at 1; 0 is not a mode.
/// </summary>
internal enum PaddleMode
{
    /// <summary>Paddle's sandbox: a separate account with test keys, no real money.</summary>
    Sandbox = 1,

    /// <summary>Paddle's live environment: the live account and real money.</summary>
    Live = 2,
}
