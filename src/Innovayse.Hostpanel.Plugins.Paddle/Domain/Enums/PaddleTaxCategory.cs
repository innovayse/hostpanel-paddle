namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

/// <summary>
/// The tax category of the product Paddle creates for an invoice (the <c>tax_category</c> setting). Paddle, as merchant of
/// record, calculates tax from it, and approves the categories per account. Read with <see cref="PaddleWire.Parse{TEnum}"/>
/// from the kebab-case word Paddle uses. Values start at 1.
/// </summary>
internal enum PaddleTaxCategory
{
    /// <summary>A word this plugin does not know; refused instead of sent.</summary>
    Unknown = 1,

    /// <summary>Paddle's general category (<c>standard</c>).</summary>
    Standard = 2,

    /// <summary>Digital goods (<c>digital-goods</c>).</summary>
    DigitalGoods = 3,

    /// <summary>Software as a service (<c>saas</c>).</summary>
    Saas = 4,

    /// <summary>Website hosting (<c>website-hosting</c>).</summary>
    WebsiteHosting = 5,

    /// <summary>Professional services (<c>professional-services</c>).</summary>
    ProfessionalServices = 6,

    /// <summary>Software programming services (<c>software-programming-services</c>).</summary>
    SoftwareProgrammingServices = 7,

    /// <summary>Implementation services (<c>implementation-services</c>).</summary>
    ImplementationServices = 8,

    /// <summary>Training services (<c>training-services</c>).</summary>
    TrainingServices = 9,

    /// <summary>Ebooks (<c>ebooks</c>).</summary>
    Ebooks = 10,
}
