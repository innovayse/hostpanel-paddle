using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The <c>meta</c> member of a Paddle answer.</summary>
/// <param name="RequestId">Paddle's correlation id, safe to quote to Paddle support.</param>
/// <param name="Pagination">The pagination of a list answer.</param>
internal sealed record PaddleMetaWire(
    [property: JsonPropertyName("request_id")] string? RequestId,
    [property: JsonPropertyName("pagination")] PaddlePaginationWire? Pagination = null);
