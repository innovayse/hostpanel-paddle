using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paddle.Domain.Webhooks;

/// <summary>
/// One webhook delivery exactly as Paddle sent it: the <c>Paddle-Signature</c> header and the raw body. The body must stay
/// byte for byte as received, because the signature is computed over it.
/// </summary>
/// <param name="Signature">The <c>Paddle-Signature</c> header, for example <c>ts=1671552777;h1=eb4d0d...</c>.</param>
/// <param name="Body">The request body, unmodified.</param>
public sealed record PaddleWebhookDelivery(string? Signature, string Body)
{
    /// <summary>The name of the header that carries the signature.</summary>
    public const string SignatureHeader = "Paddle-Signature";

    /// <summary>
    /// Prints the members a log line may carry. The signature and the body (a payer's payment details) are left out; only
    /// whether a signature is present and how long the body is are written.
    /// </summary>
    /// <param name="builder">The builder the record's <c>ToString</c> fills.</param>
    /// <returns>Always true, since members were written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("HasSignature = ").Append(!string.IsNullOrWhiteSpace(Signature)).Append(", BodyLength = ").Append(Body.Length);
        return true;
    }

    /// <summary>Builds a delivery from a header map and the raw body.</summary>
    /// <param name="headers">The request headers; names are matched without regard to case.</param>
    /// <param name="body">The raw request body.</param>
    /// <returns>The delivery; a missing header is <see langword="null"/> and makes verification fail.</returns>
    public static PaddleWebhookDelivery FromHeaders(IReadOnlyDictionary<string, string> headers, string body)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(body);

        var byName = new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
        return new PaddleWebhookDelivery(byName.GetValueOrDefault(SignatureHeader), body);
    }
}
