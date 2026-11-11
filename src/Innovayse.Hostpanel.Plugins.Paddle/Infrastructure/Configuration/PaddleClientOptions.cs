using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;

/// <summary>The environment and the API key a <see cref="PaddleApiClient"/> calls Paddle with.</summary>
internal sealed class PaddleClientOptions
{
    /// <summary>Initializes the options.</summary>
    /// <param name="mode">Which Paddle environment to call.</param>
    /// <param name="apiKey">The API key of that environment.</param>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is empty.</exception>
    public PaddleClientOptions(PaddleMode mode, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        Mode = mode;
        ApiKey = apiKey;
    }

    /// <summary>Gets which Paddle environment to call.</summary>
    public PaddleMode Mode { get; }

    /// <summary>Gets the API key; never written to a log or an exception message.</summary>
    public string ApiKey { get; }

    /// <summary>Describes the options without the key, so a log line or a failed assertion cannot leak it.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"PaddleClientOptions {{ Mode = {Mode}, ApiKey = *** }}";
    }
}
