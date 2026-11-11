using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The pagination of a list answer.</summary>
/// <param name="HasMore">Whether Paddle holds more entries than the page returned.</param>
internal sealed record PaddlePaginationWire(
    [property: JsonPropertyName("has_more")] bool HasMore);
