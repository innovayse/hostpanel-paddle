using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Webhooks;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Infrastructure.Webhooks;

/// <summary>Reading the fields the plugin needs out of a webhook event.</summary>
public class PaddleWebhookEventParserTests
{
    /// <summary>Each transaction event type implies the state the host should see.</summary>
    /// <param name="eventType">The event type.</param>
    /// <param name="expected">The state it implies.</param>
    [Theory]
    [InlineData("transaction.paid", GatewayPaymentState.Paid)]
    [InlineData("transaction.completed", GatewayPaymentState.Paid)]
    [InlineData("transaction.canceled", GatewayPaymentState.Declined)]
    [InlineData("transaction.past_due", GatewayPaymentState.Pending)]
    [InlineData("transaction.payment_failed", GatewayPaymentState.Pending)]
    public void Parse_MapsTheEventTypeToAState(string eventType, GatewayPaymentState expected)
    {
        var parsed = PaddleWebhookEventParser.Parse($$$"""{"event_id":"evt_1","event_type":"{{{eventType}}}","data":{"id":"txn_1"}}""");

        Assert.NotNull(parsed);
        Assert.Equal(expected, parsed.State);
        Assert.Equal("txn_1", parsed.GatewayOrderId);
        Assert.Equal("evt_1", parsed.Id);
    }

    /// <summary>An adjustment implies no state and names its transaction, not its own id.</summary>
    /// <param name="eventType">The event type.</param>
    [Theory]
    [InlineData("adjustment.created")]
    [InlineData("adjustment.updated")]
    public void Parse_ImpliesNoStateForAnAdjustment(string eventType)
    {
        var parsed = PaddleWebhookEventParser.Parse($$$"""{"event_id":"evt_1","event_type":"{{{eventType}}}","data":{"id":"adj_1","transaction_id":"txn_9"}}""");

        Assert.NotNull(parsed);
        Assert.Null(parsed.State);
        Assert.Equal("txn_9", parsed.GatewayOrderId);
    }

    /// <summary>An event type the plugin does not act on is still returned, with no state, so the caller can acknowledge it.</summary>
    [Fact]
    public void Parse_ReturnsNoStateForAnUnrelatedEvent()
    {
        var parsed = PaddleWebhookEventParser.Parse("""{"event_id":"evt_2","event_type":"customer.created","data":{}}""");

        Assert.NotNull(parsed);
        Assert.Null(parsed.State);
        Assert.Null(parsed.GatewayOrderId);
    }

    /// <summary>A body that is not an event reads as nothing.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"event_id":"evt_3"}""")]
    [InlineData("""{"event_type":""}""")]
    public void Parse_ReturnsNullForABodyThatIsNotAnEvent(string body)
    {
        Assert.Null(PaddleWebhookEventParser.Parse(body));
    }
}
