using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Which checkout addresses the payer may be sent to.</summary>
public sealed class PaddleCheckoutUrlsTests
{
    /// <summary>An https address that names the transaction is accepted.</summary>
    [Fact]
    public void Opens_AcceptsAnHttpsAddressForTheTransaction()
    {
        Assert.True(PaddleCheckoutUrls.Opens(PaddleSamples.CheckoutUrl, PaddleSamples.TransactionId));
        Assert.True(PaddleCheckoutUrls.Opens("https://billing.example.com/pay?a=1&_ptxn=" + PaddleSamples.TransactionId, PaddleSamples.TransactionId));
    }

    /// <summary>A missing, relative, plain http, credentialed or other-transaction address is refused.</summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/pay?_ptxn=" + PaddleSamples.TransactionId)]
    [InlineData("http://pay.paddle.io/x?_ptxn=" + PaddleSamples.TransactionId)]
    [InlineData("https://user:pass@pay.paddle.io/x?_ptxn=" + PaddleSamples.TransactionId)]
    [InlineData("https://pay.paddle.io/x?_ptxn=txn_other")]
    [InlineData("https://pay.paddle.io/x")]
    [InlineData("https://pay.paddle.io/x?other=" + PaddleSamples.TransactionId)]
    public void Opens_RefusesAnythingElse(string? url)
    {
        Assert.False(PaddleCheckoutUrls.Opens(url, PaddleSamples.TransactionId));
    }
}
