namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>One currency Paddle can settle in.</summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Paddle uses, for example <c>USD</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>840</c>.</param>
internal sealed record PaddleCurrency(string Alpha, string Numeric);
