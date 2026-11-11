using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The envelope every successful Paddle answer is wrapped in.</summary>
/// <typeparam name="T">The wire shape of the <c>data</c> member.</typeparam>
/// <param name="Data">The resource, or the list of resources.</param>
/// <param name="Meta">The request id and, for a list, the pagination.</param>
internal sealed record PaddleEnvelopeWire<T>(
    [property: JsonPropertyName("data")] T? Data,
    [property: JsonPropertyName("meta")] PaddleMetaWire? Meta = null);
