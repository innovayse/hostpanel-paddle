using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Domain;

/// <summary>Writing the tax categories as the words Paddle expects.</summary>
public sealed class PaddleTaxCategoriesTests
{
    /// <summary>Every known tax category is written back as the word it was read from.</summary>
    [Fact]
    public void ToWire_RoundTripsEveryKnownTaxCategory()
    {
        foreach (var category in Enum.GetValues<PaddleTaxCategory>().Where(c => c != PaddleTaxCategory.Unknown))
        {
            Assert.Equal(category, PaddleWire.Parse(PaddleTaxCategories.ToWire(category), PaddleTaxCategory.Unknown));
        }
    }

    /// <summary>A category is written in Paddle's kebab-case, one word for each of two categories that need a hyphen and one that does not.</summary>
    [Fact]
    public void ToWire_WritesKebabCaseWords()
    {
        Assert.Equal("standard", PaddleTaxCategories.ToWire(PaddleTaxCategory.Standard));
        Assert.Equal("website-hosting", PaddleTaxCategories.ToWire(PaddleTaxCategory.WebsiteHosting));
        Assert.Equal("software-programming-services", PaddleTaxCategories.ToWire(PaddleTaxCategory.SoftwareProgrammingServices));
    }

    /// <summary>An unknown tax category cannot be written.</summary>
    [Fact]
    public void ToWire_RefusesTheUnknownCategory()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaddleTaxCategories.ToWire(PaddleTaxCategory.Unknown));
    }

    /// <summary>A number that is not a defined category cannot be written either.</summary>
    [Fact]
    public void ToWire_RefusesAValueThatIsNotDefined()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaddleTaxCategories.ToWire((PaddleTaxCategory)999));
    }
}
