using Innovayse.Hostpanel.Plugins.Paddle.Domain;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Finding the currencies this plugin charges in.</summary>
public sealed class PaddleCurrenciesTests
{
    /// <summary>A currency is found by its alphabetic code in any case, with the numeric code the host uses.</summary>
    /// <param name="alpha">The code as given.</param>
    /// <param name="numeric">The ISO 4217 numeric code the host knows it by.</param>
    [Theory]
    [InlineData("USD", "840")]
    [InlineData("usd", "840")]
    [InlineData("Eur", "978")]
    [InlineData("JPY", "392")]
    [InlineData("GBP", "826")]
    public void FromAlpha_FindsASupportedCurrency(string alpha, string numeric)
    {
        var currency = PaddleCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(alpha.ToUpperInvariant(), currency.Alpha);
        Assert.Equal(numeric, currency.Numeric);
    }

    /// <summary>A code that is missing, empty, unknown or padded is not a currency this plugin charges in.</summary>
    /// <param name="alpha">The code as given.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("AMD")]
    [InlineData("US")]
    [InlineData(" USD")]
    public void FromAlpha_ReturnsNullForAnythingElse(string? alpha)
    {
        Assert.Null(PaddleCurrencies.FromAlpha(alpha));
    }

    /// <summary>Every code in the table has three letters and a three digit numeric code, and no two currencies share a code.</summary>
    [Fact]
    public void FromAlpha_EveryCurrencyHasWellFormedCodes()
    {
        var found = new List<PaddleCurrency>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var currency = PaddleCurrencies.FromAlpha(new string([first, second, third]));
                    if (currency is not null)
                    {
                        found.Add(currency);
                    }
                }
            }
        }

        Assert.Equal(25, found.Count);
        Assert.All(found, c => Assert.Matches("^[0-9]{3}$", c.Numeric));
        Assert.Equal(found.Count, found.Select(c => c.Numeric).Distinct().Count());
    }
}
