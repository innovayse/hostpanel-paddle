using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>The words Paddle uses for a tax category, written in one place.</summary>
internal static class PaddleTaxCategories
{
    /// <summary>Gets the word Paddle expects for a tax category.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The kebab-case word, for example <c>digital-goods</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="category"/> is <see cref="PaddleTaxCategory.Unknown"/> or not defined.</exception>
    public static string ToWire(PaddleTaxCategory category)
    {
        return category switch
        {
            PaddleTaxCategory.Standard => "standard",
            PaddleTaxCategory.DigitalGoods => "digital-goods",
            PaddleTaxCategory.Saas => "saas",
            PaddleTaxCategory.WebsiteHosting => "website-hosting",
            PaddleTaxCategory.ProfessionalServices => "professional-services",
            PaddleTaxCategory.SoftwareProgrammingServices => "software-programming-services",
            PaddleTaxCategory.ImplementationServices => "implementation-services",
            PaddleTaxCategory.TrainingServices => "training-services",
            PaddleTaxCategory.Ebooks => "ebooks",
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown Paddle tax category."),
        };
    }
}
