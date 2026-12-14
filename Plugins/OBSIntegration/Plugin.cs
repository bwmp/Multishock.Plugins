using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MultiShock.PluginSdk;
using MultiShock.PluginSdk.Flow;
using OBSIntegration.Nodes;
using OBSIntegration.Services;

namespace OBSIntegration;

/// <summary>
/// A MultiShock plugin to allow controlling parts of OBS through MultiShock.
/// </summary>
public class OBSIntegrationPlugin : IPlugin, IConfigurablePlugin, IPluginRouteProvider, IPluginWithStyles, IFlowNodeProvider, IPluginGuidedSetupProvider
{
    // ========== PLUGIN METADATA ==========
    public static readonly string PluginId = "com.multishock.obsintegration";
    public string Id => PluginId;
    public string Name => "OBS";
    public string Version => BuildStamp.Version;
    public string Description => "Connect to OBS Studio to switch scenes, toggle sources and react to stream events from a flow.";

    private ObsWebSocketService? _obsService;
    private ObsConfigService? _configService;
    private static ILogger? _logger;

    internal static ILogger? Logger => _logger;

    // ========== DEPENDENCY INJECTION ==========

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ObsWebSocketService>();
        services.AddSingleton<ObsTriggerManager>();
        services.AddSingleton<ObsConfigService>();
    }

    public void Initialize(IServiceProvider sp)
    {
        var host = sp.GetService(typeof(IPluginHost)) as IPluginHost;

        _logger = host?.CreateLogger("OBSIntegration.Plugin");
        _logger?.LogInformation("OBS Integration plugin initialized");

        _obsService = sp.GetService(typeof(ObsWebSocketService)) as ObsWebSocketService;
        _configService = sp.GetService(typeof(ObsConfigService)) as ObsConfigService;

        // Initialize the trigger manager (it subscribes to events in constructor)
        _ = sp.GetService(typeof(ObsTriggerManager)) as ObsTriggerManager;

        // Attempt auto-connect if enabled
        if (_obsService != null && _configService != null &&
            _configService.AutoConnect &&
            !_obsService.IsConnected)
        {
            _ = _obsService.ConnectAsync(
                _configService.Host,
                _configService.Port,
                _configService.Password);
        }
    }

    // ========== CONFIGURATION (IConfigurablePlugin) ==========

    // Connection settings live on the OBS page itself.
    public Type? GetConfigurationComponentType() => null;

    public Dictionary<string, object?>? GetDefaultSettings() => new()
    {
        ["enabled"] = true,
        ["host"] = "localhost",
        ["port"] = 4455,
        ["password"] = "",
        ["autoConnect"] = false,
    };

    public void OnConfigurationChanged(Dictionary<string, object?> settings)
    {
        // Auto-connect if enabled and not already connected
        if (_obsService != null && _configService != null &&
            settings.TryGetValue("autoConnect", out var autoConnect) && autoConnect is true &&
            !_obsService.IsConnected)
        {
            _ = _obsService.ConnectAsync(
                _configService.Host,
                _configService.Port,
                _configService.Password);
        }
    }

    // ========== STYLES (IPluginWithStyles) ==========

    public string GetStylesheet() => "";

    public string? GetStylesheetId() => "obsintegration-styles";

    // ========== NAVIGATION (IPluginRouteProvider) ==========

    public IEnumerable<GuidedSetupDefinition> GetGuidedSetups() =>
    [
        new GuidedSetupDefinition(
            Id: "obsintegration-setup",
            Title: "Connect OBS Studio",
            Description: "Set up the WebSocket server and verify the connection.",
            StartRoute: "/obsintegration",
            Steps:
            [
                new GuidedSetupStep("obs-server", "Enable the WebSocket server",
                    "In OBS Studio, open Tools, then WebSocket Server Settings. Enable the server, apply your changes and note the port and password. Expand this section for instructions.",
                    "[data-guided-setup='obs-server']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("obs-address", "Enter the connection details",
                    "Use localhost if OBS runs on this computer. Match the server port (usually 4455) and enter the password from OBS. Save changes before reconnecting.",
                    "[data-guided-setup='obs-address']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("obs-connect", "Check the OBS connection",
                    "Choose Connect and look for Connected and the OBS version. If the connection fails, check the settings against OBS. Selecting a scene will change the live scene.",
                    "[data-guided-setup='obs-connect']", GuidedSetupNextMode.Manual)
            ])
    ];

    public IEnumerable<NavigationItem> GetNavigationItems() =>
    [
        new NavigationItem
        {
            Text = "OBS",
            Href = "/obsintegration",
            Icon = "monitor",
            Order = 50
        }
    ];

    // ========== FLOW NODES (IFlowNodeProvider) ==========

    public IEnumerable<IFlowNode> GetNodeTypes()
    {
        // Action nodes
        yield return new SetSceneNode();
        yield return new SetSourceVisibilityNode();
        yield return new SetFilterEnabledNode();
        yield return new StartStopStreamNode();
        yield return new StartStopRecordNode();
        yield return new SetInputMuteNode();
        yield return new TriggerHotkeyNode();

        // Trigger nodes
        yield return new SceneChangedTriggerNode();
        yield return new SourceVisibilityChangedTriggerNode();
        yield return new StreamStateChangedTriggerNode();
        yield return new RecordStateChangedTriggerNode();
        yield return new InputMuteChangedTriggerNode();
        yield return new FilterEnabledChangedTriggerNode();
    }
}

