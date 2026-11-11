using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>The conversion between the host's minor units and Paddle's amount text.</summary>
public sealed class PaddleAmountsTests
{
    /// <summary>An amount is written as its digits, to the minor unit, for currencies with and without decimals.</summary>
    /// <param name="minor">The amount in minor units.</param>
    /// <param name="text">The text Paddle expects.</param>
    [Theory]
    [InlineData(1050L, "1050")]
    [InlineData(1L, "1")]
    [InlineData(100000L, "100000")]
    public void ToText_WritesTheMinorUnitsAsDigits(long minor, string text)
    {
        Assert.Equal(text, PaddleAmounts.ToText(minor));
    }

    /// <summary>Zero and negative amounts are refused, because Paddle charges and refunds positive amounts only.</summary>
    /// <param name="minor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void ToText_RefusesANonPositiveAmount(long minor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaddleAmounts.ToText(minor));
    }

    /// <summary>Paddle's text is read back to the same minor units.</summary>
    [Fact]
    public void ToMinor_ReadsPaddleText()
    {
        Assert.Equal(1050L, PaddleAmounts.ToMinor("1050"));
    }

    /// <summary>Text that is missing, signed, fractional or not a number reads as nothing, never as a guess.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-5")]
    [InlineData("10.50")]
    [InlineData("abc")]
    public void ToMinor_ReturnsNullForAnythingElse(string? text)
    {
        Assert.Null(PaddleAmounts.ToMinor(text));
    }
}
