using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Infrastructure;

/// <summary>The addresses and paths of the Paddle calls.</summary>
public sealed class PaddleEndpointsTests
{
    /// <summary>Each environment has its own host, and an undefined mode is refused.</summary>
    [Fact]
    public void BaseAddress_IsOneHostPerEnvironment()
    {
        Assert.Equal("https://sandbox-api.paddle.com", PaddleEndpoints.BaseAddress(PaddleMode.Sandbox));
        Assert.Equal("https://api.paddle.com", PaddleEndpoints.BaseAddress(PaddleMode.Live));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaddleEndpoints.BaseAddress((PaddleMode)999));
    }

    /// <summary>An id with path or query characters is escaped and cannot change the path or the query it is put in.</summary>
    [Fact]
    public void Paths_EscapeTheIdInThePathAndTheQuery()
    {
        Assert.Equal("/transactions/txn%2F..%2Fadjustments", PaddleEndpoints.Transaction("txn/../adjustments"));
        Assert.StartsWith("/adjustments?transaction_id=txn%26action%3Dx&", PaddleEndpoints.RefundsOf("txn&action=x"), StringComparison.Ordinal);
    }

    /// <summary>The refund list asks for the refunds of one transaction, the largest page and the oldest first.</summary>
    [Fact]
    public void RefundsOf_AsksForTheLargestPageOldestFirst()
    {
        Assert.Equal(
            "/adjustments?transaction_id=txn_1&action=refund&per_page=200&order_by=id[ASC]",
            PaddleEndpoints.RefundsOf("txn_1"));
    }

    /// <summary>An e-mail address is escaped in the customer query, so it cannot add a filter of its own.</summary>
    [Fact]
    public void CustomersOf_EscapesTheEmailAddress()
    {
        Assert.Equal("/customers?email=payer%2Btag%40example.com", PaddleEndpoints.CustomersOf("payer+tag@example.com"));
        Assert.Equal("/customers?email=a%40b.example%26status%3Darchived", PaddleEndpoints.CustomersOf("a@b.example&status=archived"));
    }

    /// <summary>The fixed paths are the ones the Paddle documentation names.</summary>
    [Fact]
    public void FixedPaths_AreTheDocumentedOnes()
    {
        Assert.Equal("/transactions", PaddleEndpoints.Transactions);
        Assert.Equal("/adjustments", PaddleEndpoints.Adjustments);
        Assert.Equal("/customers", PaddleEndpoints.Customers);
        Assert.Equal("/event-types", PaddleEndpoints.EventTypes);
    }
}
