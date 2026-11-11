using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The body of a failed call: an <c>error</c> object and the <c>meta</c> with the request id.</summary>
/// <param name="Error">The error detail.</param>
/// <param name="Meta">The request id.</param>
internal sealed record PaddleErrorWire(
    [property: JsonPropertyName("error")] PaddleErrorDetailWire? Error,
    [property: JsonPropertyName("meta")] PaddleMetaWire? Meta);
