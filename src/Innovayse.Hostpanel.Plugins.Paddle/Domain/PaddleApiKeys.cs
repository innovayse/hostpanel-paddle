using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>Checks an API key against the environment it is used in, so a live key is never sent to the sandbox or the other way round by a mistaken setting.</summary>
internal static class PaddleApiKeys
{
    /// <summary>The prefix of a sandbox API key.</summary>
    private const string SandboxPrefix = "pdl_sdbx_";

    /// <summary>The prefix of a live API key.</summary>
    private const string LivePrefix = "pdl_live_";

    /// <summary>Tells whether a key may be used in a mode. A key whose prefix names the other environment is refused; a key with no known prefix is left to Paddle to judge.</summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="apiKey">The API key.</param>
    /// <returns><see langword="false"/> when the key's prefix says it belongs to the other environment.</returns>
    public static bool Suits(PaddleMode mode, string apiKey)
    {
        return mode switch
        {
            PaddleMode.Sandbox => !apiKey.StartsWith(LivePrefix, StringComparison.Ordinal),
            PaddleMode.Live => !apiKey.StartsWith(SandboxPrefix, StringComparison.Ordinal),
            _ => false,
        };
    }
}
