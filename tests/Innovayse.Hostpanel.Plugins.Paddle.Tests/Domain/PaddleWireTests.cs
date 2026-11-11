using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Reading Paddle's words into enums, and writing the tax categories back.</summary>
public sealed class PaddleWireTests
{
    /// <summary>Lower-case words with underscores or hyphens map to the PascalCase members.</summary>
    /// <param name="raw">The word Paddle sent.</param>
    /// <param name="expectedName">The name of the member it names; a name, because the enum is internal and a public test cannot take it as a parameter.</param>
    [Theory]
    [InlineData("ready", nameof(PaddleTransactionStatus.Ready))]
    [InlineData("past_due", nameof(PaddleTransactionStatus.PastDue))]
    [InlineData("COMPLETED", nameof(PaddleTransactionStatus.Completed))]
    public void Parse_MapsAStatusWord(string raw, string expectedName)
    {
        Assert.Equal(Enum.Parse<PaddleTransactionStatus>(expectedName), PaddleWire.Parse(raw, PaddleTransactionStatus.Unknown));
    }

    /// <summary>A word that is missing, new, numeric or empty is unknown, so it can never count as success.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("something_new")]
    [InlineData("2")]
    [InlineData("_")]
    [InlineData("billed,ready")]
    [InlineData(" completed")]
    [InlineData("completed ")]
    public void Parse_ReturnsUnknownForAnythingElse(string? raw)
    {
        Assert.Equal(PaddleTransactionStatus.Unknown, PaddleWire.Parse(raw, PaddleTransactionStatus.Unknown));
    }

    /// <summary>The adjustment statuses and the kebab-case tax categories map.</summary>
    [Fact]
    public void Parse_MapsAdjustmentStatusesAndTaxCategories()
    {
        Assert.Equal(PaddleAdjustmentStatus.PendingApproval, PaddleWire.Parse("pending_approval", PaddleAdjustmentStatus.Unknown));
        Assert.Equal(PaddleTaxCategory.DigitalGoods, PaddleWire.Parse("digital-goods", PaddleTaxCategory.Unknown));
    }

    /// <summary>Every known tax category is written back as the word it was read from.</summary>
    [Fact]
    public void ToWire_RoundTripsEveryKnownTaxCategory()
    {
        foreach (var category in Enum.GetValues<PaddleTaxCategory>().Where(c => c != PaddleTaxCategory.Unknown))
        {
            Assert.Equal(category, PaddleWire.Parse(PaddleTaxCategories.ToWire(category), PaddleTaxCategory.Unknown));
        }
    }

    /// <summary>An unknown tax category cannot be written.</summary>
    [Fact]
    public void ToWire_RefusesTheUnknownCategory()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaddleTaxCategories.ToWire(PaddleTaxCategory.Unknown));
    }
}
