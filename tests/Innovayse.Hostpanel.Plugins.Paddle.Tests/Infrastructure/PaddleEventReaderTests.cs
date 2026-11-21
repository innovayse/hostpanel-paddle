using System.Text;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Infrastructure;

/// <summary>Reading a notification body into the transaction it concerns.</summary>
public sealed class PaddleEventReaderTests
{
    /// <summary>Reads a body text.</summary>
    /// <param name="body">The JSON text.</param>
    /// <returns>The event, or <see langword="null"/>.</returns>
    private static PaddleWebhookEvent? Read(string body)
    {
        return new PaddleEventReader().Read(Encoding.UTF8.GetBytes(body));
    }

    /// <summary>
    /// A transaction event names the transaction in <c>data.id</c>. The event type is internal to the plugin, so the
    /// cases are a table here and not theory data, which would have to be public.
    /// </summary>
    [Fact]
    public void Read_TransactionEvent_NamesTheTransaction()
    {
        (string EventType, PaddleEventType Expected)[] cases =
        [
            ("transaction.completed", PaddleEventType.TransactionCompleted),
            ("transaction.paid", PaddleEventType.TransactionPaid),
            ("transaction.payment_failed", PaddleEventType.TransactionPaymentFailed),
            ("transaction.canceled", PaddleEventType.TransactionCanceled),
        ];

        foreach (var (eventType, expected) in cases)
        {
            var read = Read(PaddleSamples.Notification(eventType, PaddleSamples.TransactionId));

            Assert.NotNull(read);
            Assert.Equal(expected, read.Type);
            Assert.Equal(PaddleSamples.TransactionId, read.OrderId);
            Assert.Null(read.AdjustmentStatus);
        }
    }

    /// <summary>
    /// An adjustment event names the transaction in <c>data.transaction_id</c> and carries the status.
    /// </summary>
    [Fact]
    public void Read_AdjustmentEvent_NamesTheTransactionAndTheStatus()
    {
        var read = Read(PaddleSamples.AdjustmentNotification("rejected"));

        Assert.NotNull(read);
        Assert.Equal(PaddleEventType.AdjustmentUpdated, read.Type);
        Assert.Equal(PaddleSamples.TransactionId, read.OrderId);
        Assert.Equal(PaddleAdjustmentStatus.Rejected, read.AdjustmentStatus);
    }

    /// <summary>
    /// A body that is not an event this plugin acts on, or names no well formed transaction id, reads as nothing.
    /// </summary>
    /// <param name="body">The body text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"event_type\":\"transaction.completed\"}")]
    [InlineData("{\"event_type\":\"transaction.completed\",\"data\":[]}")]
    [InlineData("{\"event_type\":\"transaction.completed\",\"data\":{\"id\":42}}")]
    [InlineData("{\"event_type\":\"transaction.completed\",\"data\":{\"id\":\"txn_short\"}}")]
    [InlineData("{\"event_type\":\"transaction.completed\",\"data\":{\"id\":\"TXN_01H8BXPVX398A7ZBAWB5F2Z0TD\"}}")]
    [InlineData("{\"event_type\":\"transaction.completed\",\"data\":{\"id\":\"txn_01h8bxpvx398a7zbawb5f2z0t/\"}}")]
    [InlineData("{\"event_type\":\"subscription.created\",\"data\":{\"id\":\"txn_01h8bxpvx398a7zbawb5f2z0td\"}}")]
    [InlineData("{\"event_type\":\"adjustment.updated\",\"data\":{\"id\":\"txn_01h8bxpvx398a7zbawb5f2z0td\"}}")]
    public void Read_NotAnActionableEvent_IsNull(string body)
    {
        Assert.Null(Read(body));
    }
}
