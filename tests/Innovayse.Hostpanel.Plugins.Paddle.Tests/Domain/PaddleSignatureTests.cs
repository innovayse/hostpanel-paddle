using System.Text;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Verification of the <c>Paddle-Signature</c> header.</summary>
public class PaddleSignatureTests
{
    /// <summary>The body every test signs.</summary>
    private const string Body = """{"event_id":"evt_1","event_type":"transaction.paid"}""";

    /// <summary>The Unix time of the harness clock.</summary>
    private static readonly long Ts = GatewayHarness.Now.ToUnixTimeSeconds();

    /// <summary>Verifies a header against the harness secret and clock.</summary>
    /// <param name="header">The header value.</param>
    /// <param name="body">The body.</param>
    /// <param name="secret">The secret to verify with.</param>
    /// <returns>The outcome.</returns>
    private static bool Verify(string? header, string body = Body, string secret = GatewayHarness.WebhookSecret)
    {
        return PaddleSignature.Verify(secret, new PaddleWebhookDelivery(header, Encoding.UTF8.GetBytes(body)), GatewayHarness.Now);
    }

    /// <summary>A header signed with the secret over the exact body verifies.</summary>
    [Fact]
    public void Verify_AcceptsAGenuineSignature()
    {
        Assert.True(Verify(PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts, Body)));
    }

    /// <summary>While a secret rotates the header carries two signatures and either one is enough.</summary>
    [Fact]
    public void Verify_AcceptsAnyOfSeveralSignatures()
    {
        var header = $"ts={Ts};h1={PaddleSigning.H1("old-secret", Ts, Body)};h1={PaddleSigning.H1(GatewayHarness.WebhookSecret, Ts, Body)}";

        Assert.True(Verify(header));
    }

    /// <summary>A body that is not valid UTF-8 is verified over its exact bytes, and a change to any byte is refused.</summary>
    [Fact]
    public void Verify_ChecksTheRawBytesOfABodyThatIsNotUtf8()
    {
        byte[] body = [0x7B, 0xFF, 0xFE, 0x80, 0x7D];
        var header = PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts, body);
        byte[] changed = [0x7B, 0xFF, 0xFE, 0x81, 0x7D];

        Assert.True(PaddleSignature.Verify(GatewayHarness.WebhookSecret, new PaddleWebhookDelivery(header, body), GatewayHarness.Now));
        Assert.False(PaddleSignature.Verify(GatewayHarness.WebhookSecret, new PaddleWebhookDelivery(header, changed), GatewayHarness.Now));
    }

    /// <summary>A body changed by one character, or signed with another secret, is refused.</summary>
    [Fact]
    public void Verify_RefusesATamperedBodyOrAWrongSecret()
    {
        var header = PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts, Body);

        Assert.False(Verify(header, Body + " "));
        Assert.False(Verify(PaddleSigning.Header("another-secret", Ts, Body)));
        Assert.False(Verify(header, secret: "another-secret"));
    }

    /// <summary>A timestamp changed after signing no longer matches the signature.</summary>
    [Fact]
    public void Verify_RefusesAChangedTimestamp()
    {
        var header = $"ts={Ts + 1};h1={PaddleSigning.H1(GatewayHarness.WebhookSecret, Ts, Body)}";

        Assert.False(Verify(header));
    }

    /// <summary>A genuine signature older or newer than the tolerance is refused, so a captured delivery cannot be replayed later.</summary>
    [Fact]
    public void Verify_RefusesAStaleOrFutureTimestamp()
    {
        var tolerance = (long)PaddleSignature.Tolerance.TotalSeconds;

        Assert.False(Verify(PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts - tolerance - 1, Body)));
        Assert.False(Verify(PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts + tolerance + 1, Body)));
        Assert.True(Verify(PaddleSigning.Header(GatewayHarness.WebhookSecret, Ts - tolerance + 1, Body)));
    }

    /// <summary>A header that is missing, malformed or holds non-hexadecimal text is refused without throwing.</summary>
    /// <param name="header">The header value.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("ts=abc;h1=00")]
    [InlineData("ts=1767268800")]
    [InlineData("h1=00ff")]
    [InlineData("ts=1767268800;h1=zz-not-hex")]
    [InlineData("ts=-1;h1=00")]
    [InlineData("ts=99999999999999999999;h1=00")]
    public void Verify_RefusesAMalformedHeader(string? header)
    {
        Assert.False(Verify(header));
    }
}
