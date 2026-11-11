using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>Signs a webhook body the way Paddle does, so tests can send genuine and forged deliveries.</summary>
internal static class PaddleSigning
{
    /// <summary>Computes the hexadecimal <c>h1</c> value for a body.</summary>
    /// <param name="secret">The notification destination's secret key.</param>
    /// <param name="timestamp">The Unix time in seconds written in the header.</param>
    /// <param name="body">The raw body.</param>
    /// <returns>The lower-case hexadecimal HMAC-SHA256 of <c>timestamp:body</c>.</returns>
    public static string H1(string secret, long timestamp, string body)
    {
        var mac = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes(timestamp.ToString(CultureInfo.InvariantCulture) + ":" + body));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    /// <summary>Builds a complete <c>Paddle-Signature</c> header.</summary>
    /// <param name="secret">The notification destination's secret key.</param>
    /// <param name="timestamp">The Unix time in seconds written in the header.</param>
    /// <param name="body">The raw body.</param>
    /// <returns>The header value, <c>ts=...;h1=...</c>.</returns>
    public static string Header(string secret, long timestamp, string body)
    {
        return $"ts={timestamp.ToString(CultureInfo.InvariantCulture)};h1={H1(secret, timestamp, body)}";
    }
}
