using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>
/// Checks the checkout address Paddle returns before the payer is sent to it. Paddle opens the checkout on the payment link
/// the merchant approved in the dashboard (a Paddle-hosted page or the merchant's own domain), so the host name cannot be
/// pinned to one Paddle domain; the address must be <c>https</c> and name this very transaction.
/// </summary>
internal static class PaddleCheckoutUrls
{
    /// <summary>The query parameter by which Paddle's checkout finds the transaction it opens.</summary>
    public const string TransactionParameter = "_ptxn";

    /// <summary>Tells whether an address is an <c>https</c> URL that opens the given transaction.</summary>
    /// <param name="url">The address to check; may be <see langword="null"/>, which never opens a transaction.</param>
    /// <param name="transactionId">The id of the transaction the payer is about to pay.</param>
    /// <returns><see langword="true"/> when the address is absolute, <c>https</c>, carries no credentials and names the transaction.</returns>
    public static bool Opens([NotNullWhen(true)] string? url, string transactionId)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator > 0
                && string.Equals(pair[..separator], TransactionParameter, StringComparison.Ordinal)
                && string.Equals(Uri.UnescapeDataString(pair[(separator + 1)..]), transactionId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
