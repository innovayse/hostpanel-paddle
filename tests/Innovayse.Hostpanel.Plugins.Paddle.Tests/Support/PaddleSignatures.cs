using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>
/// Signs notification bodies the way Paddle does, so a test can send a delivery the plugin must accept.
/// </summary>
internal static class PaddleSignatures
{
    /// <summary>The secret key every notification test is configured with.</summary>
    public const string Secret = "pdl_ntfset_test-VALUE";

    /// <summary>Builds the value of the <c>Paddle-Signature</c> header for a body.</summary>
    /// <param name="body">The raw body.</param>
    /// <param name="at">The moment the signature is made.</param>
    /// <param name="secret">The secret key to sign with.</param>
    /// <returns>The header value, <c>ts=...;h1=...</c>.</returns>
    public static string Header(string body, DateTimeOffset at, string secret = Secret)
    {
        var timestamp = at.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}:{body}"));
        return $"ts={timestamp};h1={Convert.ToHexString(hash).ToLowerInvariant()}";
    }
}
