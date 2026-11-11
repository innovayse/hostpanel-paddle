using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;

/// <summary>
/// Verifies the <c>Paddle-Signature</c> of a webhook delivery. The header is <c>ts=&lt;unix seconds&gt;;h1=&lt;hex&gt;</c>:
/// <c>h1</c> is the HMAC-SHA256 of <c>ts + ":" + body</c> over the raw body bytes keyed with the notification destination's secret. The header
/// carries several <c>h1</c> values while Paddle rotates a secret, and any one that matches is enough.
/// </summary>
internal static class PaddleSignature
{
    /// <summary>The header key of the timestamp.</summary>
    private const string TimestampKey = "ts";

    /// <summary>The header key of a signature.</summary>
    private const string SignatureKey = "h1";

    /// <summary>The separator between the parts of the header.</summary>
    private const char PartSeparator = ';';

    /// <summary>The separator between the key and the value of a part.</summary>
    private const char KeyValueSeparator = '=';

    /// <summary>
    /// How far the timestamp may be from the clock, in either direction. A signed delivery captured by someone else is
    /// useless after this long, so a replay is bounded; the margin covers clock drift and Paddle's retries.
    /// </summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    /// <summary>Tells whether a delivery was signed with the secret and is fresh.</summary>
    /// <param name="secret">The secret key of the notification destination.</param>
    /// <param name="delivery">The delivery as received.</param>
    /// <param name="now">The current moment.</param>
    /// <returns><see langword="true"/> only when the header is well formed, the timestamp is within <see cref="Tolerance"/> and an <c>h1</c> matches.</returns>
    public static bool Verify(string secret, PaddleWebhookDelivery delivery, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        ArgumentNullException.ThrowIfNull(delivery);

        if (string.IsNullOrWhiteSpace(delivery.Signature))
        {
            return false;
        }

        string? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in delivery.Signature.Split(PartSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf(KeyValueSeparator);
            if (separator <= 0)
            {
                continue;
            }

            var key = part[..separator];
            var value = part[(separator + 1)..];
            if (key == TimestampKey)
            {
                timestamp = value;
            }
            else if (key == SignatureKey)
            {
                signatures.Add(value);
            }
        }

        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || signatures.Count == 0
            || seconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            || (now - DateTimeOffset.FromUnixTimeSeconds(seconds)).Duration() > Tolerance)
        {
            return false;
        }

        using var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        mac.AppendData(Encoding.UTF8.GetBytes(timestamp + ":"));
        mac.AppendData(delivery.Body.Span);
        var expected = mac.GetHashAndReset();
        return signatures.Any(candidate => Matches(candidate, expected));
    }

    /// <summary>Compares one signature of the header with the expected one in constant time.</summary>
    /// <param name="candidate">The hexadecimal text from the header.</param>
    /// <param name="expected">The expected signature bytes.</param>
    /// <returns><see langword="true"/> when the text is valid hexadecimal and equals the expected bytes.</returns>
    private static bool Matches(string candidate, byte[] expected)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(candidate), expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
