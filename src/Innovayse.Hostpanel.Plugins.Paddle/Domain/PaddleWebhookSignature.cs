using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// Checks the <c>Paddle-Signature</c> header of a notification. The header reads
/// <c>ts=&lt;unix seconds&gt;;h1=&lt;hex&gt;</c>, where <c>h1</c> is the HMAC-SHA256, keyed with the secret of the
/// notification destination, of the timestamp text, a colon and the raw request body. Paddle may send more than one
/// <c>h1</c> while it rotates a secret; one match is enough.
/// </summary>
internal static class PaddleWebhookSignature
{
    /// <summary>The name of the header that carries the signature.</summary>
    public const string HeaderName = "Paddle-Signature";

    /// <summary>The part of the header that holds the unix timestamp.</summary>
    private const string TimestampPart = "ts";

    /// <summary>The part of the header that holds a signature.</summary>
    private const string SignaturePart = "h1";

    /// <summary>The separator between the parts of the header.</summary>
    private const char PartSeparator = ';';

    /// <summary>The separator between the timestamp and the body in the signed text.</summary>
    private const char Separator = ':';

    /// <summary>The sign between the name and the value of a header part.</summary>
    private const char ValueSign = '=';

    /// <summary>How the header is split: spaces around a part are ignored, an empty part is dropped.</summary>
    private const StringSplitOptions PartOptions =
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries;

    /// <summary>
    /// How far the timestamp may be from the clock, in either direction. Paddle's own examples use five seconds; five
    /// minutes absorbs clock drift between the panel and Paddle and still turns a captured request into a stale one. A
    /// replay inside the window only repeats a harmless read request.
    /// </summary>
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    /// <summary>The earliest unix timestamp that is a representable moment.</summary>
    private static readonly long FirstSecond = DateTimeOffset.MinValue.ToUnixTimeSeconds();

    /// <summary>The latest unix timestamp that is a representable moment.</summary>
    private static readonly long LastSecond = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    /// <summary>Tells whether a notification is signed by the secret and fresh.</summary>
    /// <param name="header">The value of the <c>Paddle-Signature</c> header; may be <see langword="null"/>.</param>
    /// <param name="body">The raw request body, exactly as received.</param>
    /// <param name="secret">The secret key of the notification destination; blank never validates.</param>
    /// <param name="now">The current moment.</param>
    /// <returns><see langword="true"/> when the header is well formed, fresh and one signature matches.</returns>
    public static bool IsValid(string? header, ReadOnlySpan<byte> body, string? secret, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(header) || string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        string? timestamp = null;
        List<string> signatures = [];
        foreach (var part in header.Split(PartSeparator, PartOptions))
        {
            var sign = part.IndexOf(ValueSign);
            if (sign <= 0)
            {
                continue;
            }

            var name = part[..sign];
            if (name == TimestampPart)
            {
                timestamp = part[(sign + 1)..];
            }
            else if (name == SignaturePart)
            {
                signatures.Add(part[(sign + 1)..]);
            }
        }

        if (timestamp is null
            || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || !IsFresh(seconds, now))
        {
            return false;
        }

        var expected = Sign(timestamp, body, secret);
        return signatures.Any(signature => Matches(signature, expected));
    }

    /// <summary>Tells whether a unix timestamp is within the tolerance of the clock.</summary>
    /// <param name="seconds">The timestamp as unix seconds.</param>
    /// <param name="now">The current moment.</param>
    /// <returns><see langword="true"/> when the timestamp is a moment close to <paramref name="now"/>.</returns>
    private static bool IsFresh(long seconds, DateTimeOffset now)
    {
        if (seconds < FirstSecond || seconds > LastSecond)
        {
            return false;
        }

        return (now - DateTimeOffset.FromUnixTimeSeconds(seconds)).Duration() <= Tolerance;
    }

    /// <summary>Computes the signature of a notification.</summary>
    /// <param name="timestamp">The timestamp text exactly as the header carries it.</param>
    /// <param name="body">The raw request body.</param>
    /// <param name="secret">The secret key of the notification destination.</param>
    /// <returns>The HMAC-SHA256 of <c>timestamp:body</c>.</returns>
    private static byte[] Sign(string timestamp, ReadOnlySpan<byte> body, string secret)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp + Separator);
        var payload = new byte[prefix.Length + body.Length];
        prefix.CopyTo(payload, 0);
        body.CopyTo(payload.AsSpan(prefix.Length));
        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
    }

    /// <summary>Compares a hex signature of the header with the expected one in constant time.</summary>
    /// <param name="signature">The hex text of the header, in either letter case.</param>
    /// <param name="expected">The signature the plugin computed.</param>
    /// <returns><see langword="true"/> when the text is hex of the same bytes.</returns>
    private static bool Matches(string signature, byte[] expected)
    {
        // The hex text is encoded rather than the header decoded: the framework has no decoder that reports bad input
        // without throwing, and text that is not the expected hex can never be equal to it.
        var expectedHex = Encoding.UTF8.GetBytes(Convert.ToHexString(expected));
        var actualHex = Encoding.UTF8.GetBytes(signature.ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(actualHex, expectedHex);
    }
}
