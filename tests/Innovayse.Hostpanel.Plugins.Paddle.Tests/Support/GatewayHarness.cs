using Innovayse.Hostpanel.Plugins.Paddle.Application;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>A gateway wired to the fake Paddle with sandbox settings and a fixed clock, ready for one test.</summary>
internal sealed class GatewayHarness
{
    /// <summary>The API key every harness is configured with; tests assert it never leaks.</summary>
    public const string ApiKey = "pdl_sdbx_apikey_test-VALUE";

    /// <summary>The webhook secret every harness is configured with; tests assert it never leaks.</summary>
    public const string WebhookSecret = "pdl_ntfset_test-secret-VALUE";

    /// <summary>The moment the harness clock shows.</summary>
    public static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(PaddleConfigKeys.ApiKey)] = ApiKey,
            [Key(PaddleConfigKeys.WebhookSecret)] = WebhookSecret,
            [Key(PaddleConfigKeys.Mode)] = "sandbox",
            [Key(PaddleConfigKeys.Currency)] = "USD",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Gateway = new PaddlePaymentGateway(
            configuration, NullLogger<PaddlePaymentGateway>.Instance, new HttpClient(Handler), new ManualTimeProvider(Now));
    }

    /// <summary>Gets the fake Paddle the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the gateway under test.</summary>
    public PaddlePaymentGateway Gateway { get; }

    /// <summary>Builds the full configuration key of a setting, the way the SDK base class reads it.</summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{PaddlePaymentGateway.PluginId}:{name}";
    }
}
