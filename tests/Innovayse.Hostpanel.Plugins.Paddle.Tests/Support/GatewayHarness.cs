using Innovayse.Hostpanel.Plugins.Paddle.Application;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>A gateway wired to the fake Paddle with sandbox settings, ready for one test.</summary>
internal sealed class GatewayHarness
{
    /// <summary>The API key every harness is configured with; tests assert it never leaks.</summary>
    public const string ApiKey = "pdl_sdbx_apikey_test-VALUE";

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(PaddleConfigKeys.ApiKey)] = ApiKey,
            [Key(PaddleConfigKeys.Mode)] = "sandbox",
            [Key(PaddleConfigKeys.Currency)] = "USD",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Gateway = new PaddlePaymentGateway(configuration, Logger, new HttpClient(Handler), Time);
    }

    /// <summary>Gets the clock the request timeouts of the gateway run on; a test moves it to pass a timeout without waiting.</summary>
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero));

    /// <summary>Gets the fake Paddle the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the logger the gateway writes to, which keeps every entry for assertions.</summary>
    public CapturingLogger<PaddlePaymentGateway> Logger { get; } = new();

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
