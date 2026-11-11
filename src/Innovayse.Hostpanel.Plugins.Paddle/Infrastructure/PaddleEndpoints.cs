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

    /// <summary>Gets the path and query that list the refund adjustments of a transaction, oldest first, on one page.</summary>
    /// <param name="transactionId">The Paddle transaction id; escaped so it can never change the query.</param>
    /// <returns>The path with its query.</returns>
    public static string RefundsOf(string transactionId)
    {
        return $"{Adjustments}?transaction_id={Uri.EscapeDataString(transactionId)}&action={PaddleRequests.RefundAction}&per_page={MaxAdjustmentsPerPage}&order_by=id[ASC]";
    }
}
