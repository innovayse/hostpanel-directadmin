using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DirectAdmin.Application;

namespace Innovayse.Hostpanel.Plugins.DirectAdmin.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest copied next to the test assembly.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));
        return JsonSerializer.Deserialize<PluginManifest>(text, Options)!;
    }

    /// <summary>The manifest declares version 2, a provisioning plugin owned by Innovayse, and the id the provider names.</summary>
    [Fact]
    public void Manifest_DeclaresAV2ProvisioningPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Provisioning, manifest.Type);
        Assert.Equal(DirectAdminProvisioningProvider.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("Innovayse", manifest.Author);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>The manifest promises the panel capability and its two extensions, and lists a well formed server module, as the host requires.</summary>
    [Fact]
    public void Manifest_DeclaresThePanelCapabilitiesAndAServerModule()
    {
        var manifest = Load();

        Assert.Equal(
            new[]
            {
                PluginCapabilities.ProvisioningPanel,
                PluginCapabilities.ProvisioningPanelLogin,
                PluginCapabilities.ProvisioningPanelPackages,
                PluginCapabilities.ProvisioningPanelAccountRules,
                PluginCapabilities.ProvisioningPanelReseller,
            },
            manifest.Capabilities.ToArray());
        Assert.Equal(new[] { "directadmin" }, manifest.ServerModules.ToArray());
        Assert.Empty(PluginServerModules.Validate(manifest.ServerModules));
    }

    /// <summary>
    /// Each extension the manifest declares is an interface the provider implements, and each extension the provider
    /// implements is declared, because the host refuses a declared capability the plugin lacks and never calls an undeclared one.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresEveryPanelExtensionTheProviderImplements()
    {
        var declared = Load().Capabilities;
        var provider = typeof(DirectAdminProvisioningProvider);

        Assert.Equal(declared.Contains(PluginCapabilities.ProvisioningPanelLogin), typeof(IProvisioningPanelLoginPlugin).IsAssignableFrom(provider));
        Assert.Equal(declared.Contains(PluginCapabilities.ProvisioningPanelPackages), typeof(IProvisioningPanelPackagesPlugin).IsAssignableFrom(provider));
        Assert.Equal(declared.Contains(PluginCapabilities.ProvisioningPanelAccountRules), typeof(IProvisioningPanelAccountRulesPlugin).IsAssignableFrom(provider));
        Assert.Equal(declared.Contains(PluginCapabilities.ProvisioningPanelReseller), typeof(IProvisioningPanelResellerPlugin).IsAssignableFrom(provider));
        Assert.Contains(PluginCapabilities.ProvisioningPanelAccountRules, declared);
        Assert.Contains(PluginCapabilities.ProvisioningPanelReseller, declared);
        Assert.Contains(PluginCapabilities.ProvisioningPanelLogin, declared);
        Assert.Contains(PluginCapabilities.ProvisioningPanelPackages, declared);
    }

    /// <summary>The entry point names the provider class, and that class implements the panel contract.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePanelProvider()
    {
        var type = typeof(DirectAdminProvisioningProvider).Assembly.GetType(Load().EntryPoint);

        Assert.Equal(typeof(DirectAdminProvisioningProvider), type);
        Assert.True(typeof(IProvisioningPanelPlugin).IsAssignableFrom(type));
    }

    /// <summary>The provider has the one public constructor the host activates, and it takes the configuration the host always hands over.</summary>
    [Fact]
    public void Provider_HasOnePublicConstructorThatTakesTheConfiguration()
    {
        var constructor = Assert.Single(typeof(DirectAdminProvisioningProvider).GetConstructors());

        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType.Name == "IConfiguration");
        Assert.Contains(constructor.GetParameters(), parameter => parameter.ParameterType == typeof(IPanelTransport));
    }

    /// <summary>The plugin declares no setting, because everything it needs arrives with the server; so none can be read and missing.</summary>
    [Fact]
    public void Manifest_DeclaresNoSettings()
    {
        Assert.Empty(Load().GetSettings());
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(DirectAdminProvisioningProvider).Assembly.GetName().Version!;

        Assert.Equal(Version.Parse(Load().Version), new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(DirectAdminProvisioningProvider).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>
    /// The plugin declares the reseller and account rules capabilities and reads <c>PanelSsoContext.TargetPath</c> and
    /// <c>PanelServerConnection.Password</c>, which are in Hostpanel.Sdk 3.19.0, so it needs a host of 0.12.0 or later, the first
    /// release that ships that SDK. An older host refuses a plugin built on a newer SDK than its own.
    /// </summary>
    [Fact]
    public void Manifest_MinHostVersion_IsTheFirstHostThatShipsTheSdkMembersTheCodeCalls()
    {
        Assert.Equal("0.12.0", Load().MinHostVersion);
    }

    /// <summary>The manifest names the SDK package version the plugin was built against, the one pinned in the project.</summary>
    [Fact]
    public void Manifest_SdkPackageVersion_IsTheOnePinnedInTheProject()
    {
        Assert.Equal("3.19.0", Load().SdkPackageVersion);
        var sdk = typeof(DirectAdminProvisioningProvider).Assembly.GetReferencedAssemblies().Single(name => name.Name == "Hostpanel.Sdk");
        Assert.Equal(3, sdk.Version!.Major);
        Assert.Equal(19, sdk.Version.Minor);
    }
}
