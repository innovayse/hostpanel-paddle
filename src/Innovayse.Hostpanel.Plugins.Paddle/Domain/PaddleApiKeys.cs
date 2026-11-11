using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>Checks an API key against the environment it is used in, so a live key is never sent to the sandbox, a sandbox key never to live, and a key of unknown origin never anywhere.</summary>
internal static class PaddleApiKeys
{
    /// <summary>The prefix of a sandbox API key.</summary>
    private const string SandboxPrefix = "pdl_sdbx_";

    /// <summary>The prefix of a live API key.</summary>
    private const string LivePrefix = "pdl_live_";

    /// <summary>Tells whether a key may be used in a mode. Only a sandbox key suits the sandbox and only a live key suits live; a key with any other prefix is refused.</summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="apiKey">The API key.</param>
    /// <returns><see langword="true"/> only when the key's prefix names the environment of the mode.</returns>
    public static bool Suits(PaddleMode mode, string apiKey)
    {
        return mode switch
        {
            PaddleMode.Sandbox => apiKey.StartsWith(SandboxPrefix, StringComparison.Ordinal),
            PaddleMode.Live => apiKey.StartsWith(LivePrefix, StringComparison.Ordinal),
            _ => false,
        };
    }
}
