namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>The names of the operations this plugin performs against Paddle, written once so a log line, an exception message and a caller agree on them.</summary>
internal static class PaddleOperations
{
    /// <summary>Creating the transaction the payer pays.</summary>
    public const string CreateTransaction = "create transaction";

    /// <summary>Reading a transaction.</summary>
    public const string GetTransaction = "get transaction";

    /// <summary>Listing the refund adjustments of a transaction.</summary>
    public const string ListRefunds = "list refunds";

    /// <summary>Creating a refund adjustment.</summary>
    public const string CreateRefund = "create refund";

    /// <summary>Looking for the customer of an e-mail address.</summary>
    public const string FindCustomer = "find customer";

    /// <summary>Creating a customer.</summary>
    public const string CreateCustomer = "create customer";

    /// <summary>Canceling a transaction that is not paid.</summary>
    public const string CancelTransaction = "cancel transaction";

    /// <summary>The cheap authenticated read behind the Test Connection button.</summary>
    public const string CheckConnection = "check connection";
}
