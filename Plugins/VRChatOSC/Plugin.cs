using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MultiShock.PluginSdk;
using MultiShock.PluginSdk.Flow;
using VRChatOSC.Components.Config;
using VRChatOSC.Nodes;
using VRChatOSC.Services;

namespace VRChatOSC;

/// <summary>
/// OSC send/receive integration for VRChat using FastOSC.
/// </summary>
public class VRChatOSCPlugin : IPlugin, IConfigurablePlugin, IPluginRouteProvider, IPluginWithStyles, IFlowNodeProvider, IPluginGuidedSetupProvider
{
    public const string PluginId = "com.multishock.vrchatosc";

    public string Id => PluginId;

    public string Name => "VRChat OSC";

    public string Version => BuildStamp.Version;

    public string Description => "Send OSC messages and use incoming avatar parameters in flows.";

    private VRChatOscSettingsService? _settingsService;
    private VRChatOscConnectionManager? _connectionManager;
    private static ILogger? _logger;

    internal static ILogger? Logger => _logger;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<VRChatOscSettingsService>();
        services.AddSingleton<VRChatOscConnectionManager>();
        services.AddSingleton<VRChatOSCTriggerManager>();
    }

    public void Initialize(IServiceProvider sp)
    {
        var host = sp.GetService(typeof(IPluginHost)) as IPluginHost;

        _logger = host?.CreateLogger("VRChatOSC.Plugin");
        _logger?.LogInformation("VRChatOSC plugin initialized");

        _settingsService = sp.GetService(typeof(VRChatOscSettingsService)) as VRChatOscSettingsService;
        _connectionManager = sp.GetService(typeof(VRChatOscConnectionManager)) as VRChatOscConnectionManager;

        _ = sp.GetService(typeof(VRChatOSCTriggerManager)) as VRChatOSCTriggerManager;

        if (_settingsService != null &&
            _connectionManager != null &&
            _settingsService.Enabled &&
            _settingsService.AutoStart)
        {
            _ = _connectionManager.StartAsync();
        }
    }

    public Type? GetConfigurationComponentType() => typeof(PluginConfigComponent);

    public Dictionary<string, object?>? GetDefaultSettings() => new()
    {
        ["enabled"] = true,
        ["autoStart"] = true,
        ["useAnyAvailablePort"] = true,
        ["oscQueryEnabled"] = true,
        ["preferOscQueryDiscoveredEndpoint"] = true,
        ["oscQueryClientName"] = "VRChat-Client",
        ["oscQueryRefreshIntervalMs"] = 2500,
        ["remoteHost"] = "127.0.0.1",
        ["sendPort"] = 9000,
        ["receiveBindHost"] = "127.0.0.1",
        ["receivePort"] = 9001,
        ["reconnectDelayMs"] = 2000,
        ["receiveBufferSize"] = 8192,
    };

    public void OnConfigurationChanged(Dictionary<string, object?> settings)
    {
        if (_settingsService == null || _connectionManager == null)
        {
            return;
        }

        _settingsService.ApplySettings(settings);
        _ = ApplyRuntimeConfigurationAsync();
    }

    private async Task ApplyRuntimeConfigurationAsync()
    {
        if (_settingsService == null || _connectionManager == null)
        {
            return;
        }

        if (!_settingsService.Enabled || !_settingsService.AutoStart)
        {
            await _connectionManager.StopAsync();
            return;
        }

        await _connectionManager.StartAsync();
        await _connectionManager.ReconnectAsync();
    }

    public string GetStylesheet() => "";

    public string? GetStylesheetId() => "vrchatosc-styles";

    // ========== NAVIGATION (IPluginRouteProvider) ==========

    public IEnumerable<GuidedSetupDefinition> GetGuidedSetups() =>
    [
        new GuidedSetupDefinition(
            Id: "vrchatosc-setup",
            Title: "Connect VRChat OSC",
            Description: "Check the listener and verify that avatar data reaches MultiShock.",
            StartRoute: "/vrchatosc",
            Steps:
            [
                new GuidedSetupStep("osc-start", "Enable OSC in VRChat",
                    "Turn on OSC in VRChat. If the listener is stopped, choose Start. If Start is disabled, open Settings, turn on OSC enabled, save and return here.",
                    "[data-guided-setup='osc-start']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("osc-connection", "Check the receive endpoint",
                    "OSC ready means the listener is open. Check the local receive endpoint and the OSCQuery status. A recent incoming message confirms data is arriving.",
                    "[data-guided-setup='osc-connection']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("osc-received", "Verify incoming messages",
                    "Change an avatar parameter in VRChat and look for its address and value here. Use that parameter in an Avatar Parameter Changed trigger in Flows.",
                    "[data-guided-setup='osc-received']", GuidedSetupNextMode.Manual)
            ])
    ];

    public IEnumerable<NavigationItem> GetNavigationItems() =>
    [
        new NavigationItem
        {
            Text = "VRChat OSC",
            Href = "/vrchatosc",
            Icon = "radio",
            Order = 50
        }
    ];

    public IEnumerable<IFlowNode> GetNodeTypes()
    {
        yield return new OscMessageReceivedTriggerNode();
        yield return new AvatarParameterTriggerNode();
        yield return new ContactPhysboneTriggerNode();
        yield return new SendOscMessageActionNode();
        yield return new SendChatboxMessageActionNode();
    }
}
