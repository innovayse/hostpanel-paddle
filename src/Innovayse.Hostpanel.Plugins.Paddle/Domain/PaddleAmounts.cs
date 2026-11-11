using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// The conversion between the host's integer minor units and Paddle's amount text. Paddle writes an amount as a string of
/// the currency's lowest denomination (<c>"1050"</c> for 10.50 US dollars, <c>"1050"</c> for 1050 yen), which is exactly the
/// host's minor unit, so the conversion is the digits and nothing else. It lives here so no other place formats or parses one.
/// </summary>
internal static class PaddleAmounts
{
    /// <summary>Writes an amount in minor units as the text Paddle expects.</summary>
    /// <param name="amountMinor">The amount in the host's minor units; positive.</param>
    /// <returns>The digits, for example <c>1050</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static string ToText(long amountMinor)
    {
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "An amount must be positive.");
        }

        return amountMinor.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Reads Paddle's amount text back into minor units.</summary>
    /// <param name="text">The amount as Paddle wrote it; may be <see langword="null"/>.</param>
    /// <returns>The amount in minor units, or <see langword="null"/> when the text is missing or not a whole number.</returns>
    public static long? ToMinor(string? text)
    {
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var minor) ? minor : null;
    }
}
