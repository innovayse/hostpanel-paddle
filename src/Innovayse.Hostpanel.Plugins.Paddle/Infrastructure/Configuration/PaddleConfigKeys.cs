namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class PaddleConfigKeys
{
    /// <summary>The Paddle API key; stored encrypted by the host.</summary>
    public const string ApiKey = "api_key";

    /// <summary>The environment, <c>sandbox</c> or <c>live</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>The tax category of the product Paddle creates for an invoice.</summary>
    public const string TaxCategory = "tax_category";

    /// <summary>The secret key of the Paddle notification destination, which signs every notification.</summary>
    public const string WebhookSecret = "webhook_secret";
}
