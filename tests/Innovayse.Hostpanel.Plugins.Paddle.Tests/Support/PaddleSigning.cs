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
    /// <param name="body">The raw body bytes.</param>
    /// <returns>The lower-case hexadecimal HMAC-SHA256 of <c>timestamp:body</c>.</returns>
    public static string H1(string secret, long timestamp, byte[] body)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp.ToString(CultureInfo.InvariantCulture) + ":");
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), prefix.Concat(body).ToArray());
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    /// <summary>Computes the hexadecimal <c>h1</c> value for a text body sent as UTF-8.</summary>
    /// <param name="secret">The notification destination's secret key.</param>
    /// <param name="timestamp">The Unix time in seconds written in the header.</param>
    /// <param name="body">The body text.</param>
    /// <returns>The lower-case hexadecimal HMAC-SHA256 of <c>timestamp:body</c>.</returns>
    public static string H1(string secret, long timestamp, string body)
    {
        return H1(secret, timestamp, Encoding.UTF8.GetBytes(body));
    }

    /// <summary>Builds a complete <c>Paddle-Signature</c> header.</summary>
    /// <param name="secret">The notification destination's secret key.</param>
    /// <param name="timestamp">The Unix time in seconds written in the header.</param>
    /// <param name="body">The raw body bytes.</param>
    /// <returns>The header value, <c>ts=...;h1=...</c>.</returns>
    public static string Header(string secret, long timestamp, byte[] body)
    {
        return $"ts={timestamp.ToString(CultureInfo.InvariantCulture)};h1={H1(secret, timestamp, body)}";
    }

    /// <summary>Builds a complete <c>Paddle-Signature</c> header for a text body sent as UTF-8.</summary>
    /// <param name="secret">The notification destination's secret key.</param>
    /// <param name="timestamp">The Unix time in seconds written in the header.</param>
    /// <param name="body">The body text.</param>
    /// <returns>The header value.</returns>
    public static string Header(string secret, long timestamp, string body)
    {
        return Header(secret, timestamp, Encoding.UTF8.GetBytes(body));
    }
}
