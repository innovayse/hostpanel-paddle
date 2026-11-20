using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paddle.Infrastructure;

/// <summary>The Paddle Billing endpoints this plugin calls, from the Transactions and Adjustments documentation.</summary>
internal static class PaddleEndpoints
{
    /// <summary>The host of the sandbox environment.</summary>
    public const string SandboxBaseAddress = "https://sandbox-api.paddle.com";

    /// <summary>The host of the live environment.</summary>
    public const string LiveBaseAddress = "https://api.paddle.com";

    /// <summary>The collection of transactions: create one with a POST.</summary>
    public const string Transactions = "/transactions";

    /// <summary>The collection of adjustments: create a refund with a POST.</summary>
    public const string Adjustments = "/adjustments";

    /// <summary>The collection of customers: create one with a POST, or list the ones of an e-mail address.</summary>
    public const string Customers = "/customers";

    /// <summary>The list of event types, a cheap authenticated read that needs no id.</summary>
    public const string EventTypes = "/event-types";

    /// <summary>The query key that narrows a list of customers to an e-mail address.</summary>
    private const string EmailKey = "email";

    /// <summary>The query key that narrows a list of adjustments to one transaction.</summary>
    private const string TransactionIdKey = "transaction_id";

    /// <summary>The query key that narrows a list of adjustments to one action.</summary>
    private const string ActionKey = "action";

    /// <summary>The query key that sets the page size of a list.</summary>
    private const string PerPageKey = "per_page";

    /// <summary>The query key that orders a list.</summary>
    private const string OrderByKey = "order_by";

    /// <summary>The ordering of a list by id, oldest first.</summary>
    private const string OldestFirst = "id[ASC]";

    /// <summary>The most adjustments Paddle returns on one page.</summary>
    public const int MaxAdjustmentsPerPage = 200;

    /// <summary>Gets the host of an environment.</summary>
    /// <param name="mode">The environment.</param>
    /// <returns>The base address, without a trailing slash.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string BaseAddress(PaddleMode mode)
    {
        return mode switch
        {
            PaddleMode.Sandbox => SandboxBaseAddress,
            PaddleMode.Live => LiveBaseAddress,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Paddle mode."),
        };
    }

    /// <summary>Gets the path of one transaction.</summary>
    /// <param name="transactionId">The Paddle transaction id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Transaction(string transactionId)
    {
        return $"{Transactions}/{Uri.EscapeDataString(transactionId)}";
    }

    /// <summary>Gets the path and query that list the active customers of one e-mail address.</summary>
    /// <param name="email">The e-mail address; escaped so it can never change the query.</param>
    /// <returns>The path with its query.</returns>
    public static string CustomersOf(string email)
    {
        return $"{Customers}?{EmailKey}={Uri.EscapeDataString(email)}";
    }

    /// <summary>Gets the path and query that list the refund adjustments of a transaction, oldest first, on one page.</summary>
    /// <param name="transactionId">The Paddle transaction id; escaped so it can never change the query.</param>
    /// <returns>The path with its query.</returns>
    public static string RefundsOf(string transactionId)
    {
        return $"{Adjustments}?{TransactionIdKey}={Uri.EscapeDataString(transactionId)}&{ActionKey}={PaddleAdjustmentActions.Refund}"
            + $"&{PerPageKey}={MaxAdjustmentsPerPage}&{OrderByKey}={OldestFirst}";
    }
}
