using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;

/// <summary>The port that reads the body of a Paddle notification whose signature has already been verified.</summary>
internal interface IPaddleEventReader
{
    /// <summary>Reads a notification body into the facts the plugin acts on.</summary>
    /// <param name="body">The raw request body; its signature was verified by the caller.</param>
    /// <returns>
    /// The event, or <see langword="null"/> when the body is not JSON, is an event this plugin does not act on, or does
    /// not name a well formed transaction id.
    /// </returns>
    PaddleWebhookEvent? Read(ReadOnlyMemory<byte> body);
}
