using System.Globalization;
using System.Text;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>
/// The <c>Paddle-Signature</c> check: signed, fresh, constant time, and fail closed on anything else.
/// </summary>
public sealed class PaddleWebhookSignatureTests
{
    /// <summary>The body every test signs.</summary>
    private const string Body = "{\"event_type\":\"transaction.completed\"}";

    /// <summary>The moment every test treats as now.</summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    /// <summary>A header with a fresh timestamp and the given signature text.</summary>
    /// <param name="signature">The h1 value.</param>
    /// <returns>The header.</returns>
    private static string HeaderWith(string signature)
    {
        return $"ts={Now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)};h1={signature}";
    }

    /// <summary>Checks a body against a header at the fixed moment, with the test secret unless one is given.</summary>
    /// <param name="header">The header value.</param>
    /// <param name="body">The body as received.</param>
    /// <param name="secret">The secret to check against.</param>
    /// <returns>The verdict.</returns>
    private static bool Check(string? header, string body = Body, string? secret = PaddleSignatures.Secret)
    {
        return PaddleWebhookSignature.IsValid(header, Encoding.UTF8.GetBytes(body), secret, Now);
    }

    /// <summary>A fresh header signed with the secret over the exact body is valid.</summary>
    [Fact]
    public void IsValid_SignedAndFresh_IsTrue()
    {
        Assert.True(Check(PaddleSignatures.Header(Body, Now)));
    }

    /// <summary>A body that changed after signing is refused.</summary>
    [Fact]
    public void IsValid_ChangedBody_IsFalse()
    {
        Assert.False(Check(PaddleSignatures.Header(Body, Now), Body + " "));
    }

    /// <summary>A signature made with another secret is refused.</summary>
    [Fact]
    public void IsValid_OtherSecret_IsFalse()
    {
        Assert.False(Check(PaddleSignatures.Header(Body, Now, "another-secret")));
    }

    /// <summary>A blank secret never validates, even a header signed with the empty key.</summary>
    /// <param name="secret">The configured secret.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void IsValid_BlankSecret_IsFalse(string? secret)
    {
        Assert.False(Check(PaddleSignatures.Header(Body, Now, secret ?? string.Empty), Body, secret));
    }

    /// <summary>A timestamp outside the window is refused, one inside it is accepted.</summary>
    /// <param name="offsetSeconds">How far the timestamp is from now, negative for the past.</param>
    /// <param name="expected">The expected verdict.</param>
    [Theory]
    [InlineData(-299, true)]
    [InlineData(299, true)]
    [InlineData(-301, false)]
    [InlineData(301, false)]
    public void IsValid_Timestamp_IsHeldToTheWindow(int offsetSeconds, bool expected)
    {
        Assert.Equal(expected, Check(PaddleSignatures.Header(Body, Now.AddSeconds(offsetSeconds))));
    }

    /// <summary>A missing or malformed header is refused.</summary>
    /// <param name="header">The header value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("ts=1;h1")]
    [InlineData("h1=abcd")]
    [InlineData("ts=abc;h1=abcd")]
    [InlineData("ts=-5;h1=abcd")]
    [InlineData("ts=99999999999999999999;h1=abcd")]
    public void IsValid_MalformedHeader_IsFalse(string? header)
    {
        Assert.False(Check(header));
    }

    /// <summary>A signature that is not hex or has the wrong length is refused without throwing.</summary>
    /// <param name="signature">The h1 value.</param>
    [Theory]
    [InlineData("zz")]
    [InlineData("abcd")]
    [InlineData("")]
    public void IsValid_SignatureThatIsNotTheRightHex_IsFalse(string signature)
    {
        Assert.False(Check(HeaderWith(signature)));
    }

    /// <summary>During a secret rotation Paddle sends several signatures, and one match is enough.</summary>
    [Fact]
    public void IsValid_SeveralSignatures_AcceptsWhenOneMatches()
    {
        var parts = PaddleSignatures.Header(Body, Now).Split(';');

        Assert.True(Check($"{parts[0]};h1=00;{parts[1]}"));
    }
}
