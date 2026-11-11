namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>The currencies this plugin charges in. Paddle takes an amount in the currency's minor unit, the same unit the host uses.</summary>
internal static class PaddleCurrencies
{
    /// <summary>The currencies offered in the <c>currency</c> setting; each is one Paddle lists as a checkout currency.</summary>
    private static readonly PaddleCurrency[] Supported =
    [
        new("AUD", "036"),
        new("BRL", "986"),
        new("CAD", "124"),
        new("CHF", "756"),
        new("CNY", "156"),
        new("CZK", "203"),
        new("DKK", "208"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("HKD", "344"),
        new("ILS", "376"),
        new("INR", "356"),
        new("JPY", "392"),
        new("KRW", "410"),
        new("MXN", "484"),
        new("NOK", "578"),
        new("NZD", "554"),
        new("PLN", "985"),
        new("SEK", "752"),
        new("SGD", "702"),
        new("THB", "764"),
        new("TRY", "949"),
        new("UAH", "980"),
        new("USD", "840"),
        new("ZAR", "710"),
    ];

    /// <summary>Gets every supported currency.</summary>
    public static IReadOnlyList<PaddleCurrency> All => Supported;

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static PaddleCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
