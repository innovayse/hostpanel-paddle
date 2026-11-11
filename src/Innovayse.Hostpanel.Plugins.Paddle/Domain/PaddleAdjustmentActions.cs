namespace Innovayse.Hostpanel.Plugins.Paddle.Domain;

/// <summary>The adjustment actions Paddle knows, of which this plugin uses one; the word is written once for the request body and the list query.</summary>
internal static class PaddleAdjustmentActions
{
    /// <summary>The action that returns money to the payer.</summary>
    public const string Refund = "refund";
}
