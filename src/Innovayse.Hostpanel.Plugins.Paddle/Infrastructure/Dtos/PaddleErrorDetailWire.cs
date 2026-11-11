using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Dtos;

/// <summary>The <c>error</c> object of a failed call. Only the code is read; the free-text detail is never kept.</summary>
/// <param name="Code">Paddle's machine-readable error code, for example <c>not_found</c>.</param>
internal sealed record PaddleErrorDetailWire(
    [property: JsonPropertyName("code")] string? Code);
