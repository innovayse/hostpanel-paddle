using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Paddle.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Json;

/// <summary>Reads the JSON a Paddle notification carries into the facts the plugin acts on.</summary>
internal sealed class PaddleEventReader : IPaddleEventReader
{
    /// <summary>The fixed prefix of a Paddle transaction id.</summary>
    private const string TransactionPrefix = "txn_";

    /// <summary>The number of lower case letters and digits after the prefix of a transaction id.</summary>
    private const int TransactionIdSuffixLength = 26;

    /// <summary>The envelope property that names the event.</summary>
    private const string EventTypeProperty = "event_type";

    /// <summary>The envelope property that holds the entity the event is about.</summary>
    private const string DataProperty = "data";

    /// <summary>The property of a transaction that holds its id.</summary>
    private const string IdProperty = "id";

    /// <summary>The property of an adjustment that holds the id of its transaction.</summary>
    private const string TransactionIdProperty = "transaction_id";

    /// <summary>The property of an adjustment that holds its status.</summary>
    private const string StatusProperty = "status";

    /// <inheritdoc/>
    public PaddleWebhookEvent? Read(ReadOnlyMemory<byte> body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(DataProperty, out var data)
                || data.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var type = TypeOf(Text(root, EventTypeProperty));
            return type switch
            {
                PaddleEventType.Unknown => null,
                PaddleEventType.AdjustmentUpdated => Adjustment(type, data),
                _ => Transaction(type, data),
            };
        }
    }

    /// <summary>Tells whether a text is a well formed Paddle transaction id.</summary>
    /// <param name="id">The text to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for <c>txn_</c> followed by 26 lower case letters or digits.</returns>
    private static bool IsTransactionId(string? id)
    {
        return id is not null
            && id.Length == TransactionPrefix.Length + TransactionIdSuffixLength
            && id.StartsWith(TransactionPrefix, StringComparison.Ordinal)
            && id.Skip(TransactionPrefix.Length).All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c));
    }

    /// <summary>Reads a transaction event, whose transaction id is <c>data.id</c>.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="data">The <c>data</c> object.</param>
    /// <returns>The event, or <see langword="null"/> when the id is not a transaction id.</returns>
    private static PaddleWebhookEvent? Transaction(PaddleEventType type, JsonElement data)
    {
        return Text(data, IdProperty) is { } id && IsTransactionId(id) ? new PaddleWebhookEvent(type, id, null) : null;
    }

    /// <summary>Reads an adjustment event, whose transaction id is <c>data.transaction_id</c>.</summary>
    /// <param name="type">The event type.</param>
    /// <param name="data">The <c>data</c> object.</param>
    /// <returns>The event, or <see langword="null"/> when the transaction id is not one.</returns>
    private static PaddleWebhookEvent? Adjustment(PaddleEventType type, JsonElement data)
    {
        if (Text(data, TransactionIdProperty) is not { } id || !IsTransactionId(id))
        {
            return null;
        }

        var status = PaddleWire.Parse(Text(data, StatusProperty), PaddleAdjustmentStatus.Unknown);
        return new PaddleWebhookEvent(type, id, status);
    }

    /// <summary>Maps the <c>event_type</c> text to the events this plugin acts on.</summary>
    /// <param name="eventType">The text Paddle sent; may be <see langword="null"/>.</param>
    /// <returns>The event, or <see cref="PaddleEventType.Unknown"/>.</returns>
    private static PaddleEventType TypeOf(string? eventType)
    {
        return eventType switch
        {
            PaddleEventTypes.TransactionCompleted => PaddleEventType.TransactionCompleted,
            PaddleEventTypes.TransactionPaid => PaddleEventType.TransactionPaid,
            PaddleEventTypes.TransactionPaymentFailed => PaddleEventType.TransactionPaymentFailed,
            PaddleEventTypes.TransactionCanceled => PaddleEventType.TransactionCanceled,
            PaddleEventTypes.AdjustmentUpdated => PaddleEventType.AdjustmentUpdated,
            _ => PaddleEventType.Unknown,
        };
    }

    /// <summary>Reads a string property of an object.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The text, or <see langword="null"/> when the property is missing or not a string.</returns>
    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
