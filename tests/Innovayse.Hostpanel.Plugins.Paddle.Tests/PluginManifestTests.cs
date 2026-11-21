using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paddle.Application;
using Innovayse.Hostpanel.Plugins.Paddle.Domain;
using Innovayse.Hostpanel.Plugins.Paddle.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paddle.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>The SHA-256 of the official logo shapes, each as <c>fill|path data</c>, joined by a line feed, in file order.</summary>
    private const string OfficialLogoShapesDigest = "fa68521f06673f25921b9482ed347fc296557181a26bbc185964e82e97f3c3f4";

    /// <summary>Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest as written in the repository.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        return JsonSerializer.Deserialize<PluginManifest>(PluginFiles.ReadManifestText(), Options)!;
    }

    /// <summary>The manifest declares version 2, a payment plugin, and the id the code reads its settings under.</summary>
    [Fact]
    public void Manifest_DeclaresAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(PaddlePaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The plugin declares the endpoints capability and one callback route, the notification webhook, and the gateway
    /// implements the contract behind it. The route has no permission and does not stream, and no client or admin route
    /// is declared.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheEndpointsCapabilityAndTheWebhookRoute()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Endpoints }, manifest.Capabilities.ToArray());
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(PaddlePaymentGateway)));
        var route = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, route.Method);
        Assert.Equal("/webhook", route.Path);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
    }

    /// <summary>The gateway can cancel an unpaid transaction and reports the status behind Test Connection; the host finds both by the interface, so neither needs a manifest capability.</summary>
    [Fact]
    public void Gateway_IsACancelAndStatusPlugin()
    {
        Assert.True(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(PaddlePaymentGateway)));
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(PaddlePaymentGateway)));
    }

    /// <summary>The gateway has one public constructor, the factory one the activator calls, and the one that takes a clock stays internal.</summary>
    [Fact]
    public void Gateway_ExposesOnlyTheFactoryConstructorToTheActivator()
    {
        var constructor = Assert.Single(typeof(PaddlePaymentGateway).GetConstructors());

        Assert.DoesNotContain(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(TimeProvider));
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IHttpClientFactory));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(PaddlePaymentGateway).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>The entry point names the gateway class, and that class implements the payment contract.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(PaddlePaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(PaddlePaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(PaddlePaymentGateway).Assembly.GetName().Version!;

        Assert.Equal(Version.Parse(Load().Version), new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>The settings are typed: the secret is a secret, the mode is a select of sandbox and live, and the required ones are marked.</summary>
    [Fact]
    public void Manifest_DeclaresTypedSettings()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[PaddleConfigKeys.ApiKey].Type);
        Assert.True(settings[PaddleConfigKeys.ApiKey].Required);

        var mode = settings[PaddleConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.Equal(new[] { "sandbox", "live" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("sandbox", mode.Default);

        Assert.Equal(PluginSettingType.Select, settings[PaddleConfigKeys.Currency].Type);
        Assert.Equal(PluginSettingType.Select, settings[PaddleConfigKeys.TaxCategory].Type);

        Assert.Equal(PluginSettingType.Secret, settings[PaddleConfigKeys.WebhookSecret].Type);
        Assert.False(settings[PaddleConfigKeys.WebhookSecret].Required);
    }

    /// <summary>Every setting key the code reads is declared, and nothing is declared that the code ignores.</summary>
    [Fact]
    public void Manifest_DeclaresExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            PaddleConfigKeys.ApiKey,
            PaddleConfigKeys.Mode,
            PaddleConfigKeys.Currency,
            PaddleConfigKeys.TaxCategory,
            PaddleConfigKeys.WebhookSecret,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>The currency select offers exactly the currencies the code charges in: each one is known to the code, and the code knows no three letter currency the select leaves out.</summary>
    [Fact]
    public void Manifest_CurrencySelect_OffersExactlyTheCurrenciesTheCodeChargesIn()
    {
        var offered = Load().GetSettings().Single(s => s.Key == PaddleConfigKeys.Currency).Options.Select(o => o.Value).OrderBy(v => v, StringComparer.Ordinal).ToList();
        var known = new List<string>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var alpha = new string([first, second, third]);
                    if (PaddleCurrencies.FromAlpha(alpha) is not null)
                    {
                        known.Add(alpha);
                    }
                }
            }
        }

        Assert.NotEmpty(offered);
        Assert.Equal(known, offered);
    }

    /// <summary>The tax category select offers exactly the categories the code can write.</summary>
    [Fact]
    public void Manifest_OffersExactlyTheKnownTaxCategories()
    {
        var offered = Load().GetSettings().Single(s => s.Key == PaddleConfigKeys.TaxCategory).Options.Select(o => o.Value).OrderBy(v => v, StringComparer.Ordinal);
        var known = Enum.GetValues<PaddleTaxCategory>().Where(c => c != PaddleTaxCategory.Unknown).Select(PaddleTaxCategories.ToWire).OrderBy(v => v, StringComparer.Ordinal);

        Assert.Equal(known, offered);
    }

    /// <summary>The select defaults are real options.</summary>
    [Fact]
    public void Manifest_SelectDefaultsAreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_DefinesTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(texts.Values, text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTextsAreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// The icon is Paddle's official logo: the fill and the path data of every shape hash to the value taken from the logo
    /// files Paddle publishes (the light on dark file at the source named in the readme), so an edit or a redraw fails here.
    /// </summary>
    [Fact]
    public void Manifest_IconUsesTheOfficialLogoShapes()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "icon.svg");
        var shapes = XDocument.Load(path).Descendants()
            .Where(e => e.Name.LocalName == "path")
            .Select(e => (string?)e.Attribute("fill") + "|" + (string?)e.Attribute("d"))
            .ToList();

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", shapes)))).ToLowerInvariant();

        Assert.Equal(OfficialLogoShapesDigest, digest);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships
    /// and is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        var path = Path.Combine(AppContext.BaseDirectory, icon!);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = XDocument.Load(path).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[] { "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set" };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase), $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.StartsWith("#", attribute.Value);
                }

                if (attribute.Name.LocalName != "xmlns" && attribute.Name.NamespaceName != "http://www.w3.org/2000/xmlns/")
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
