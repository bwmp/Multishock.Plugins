using Microsoft.Extensions.DependencyInjection;
using MultiShock.PluginSdk;
using WebSocketControl.Services;

namespace WebSocketControl;

public sealed class WebSocketControlPlugin : IReloadablePlugin, IPluginRouteProvider, IPluginGuidedSetupProvider
{
    public const string PluginId = "com.multishock.websocketcontrol";

    public string Id => PluginId;
    public string Name => "WebSocket control";
    public string Version => typeof(WebSocketControlPlugin).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
    public string Description => "Let local applications send device commands to MultiShock.";
    public IServiceProvider PluginServices { get; private set; } = null!;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<WebSocketControlSettings>();
        services.AddSingleton<WebSocketControlServer>();
    }

    public void Initialize(IServiceProvider serviceProvider)
    {
        PluginServices = serviceProvider;
        var server = serviceProvider.GetRequiredService<WebSocketControlServer>();
        if (server.Settings.Enabled)
            server.Start();
    }

    public void OnUnloading() => PluginServices.GetService<WebSocketControlServer>()?.Stop();

    public IEnumerable<GuidedSetupDefinition> GetGuidedSetups() =>
    [
        new GuidedSetupDefinition(
            Id: "websocket-control-setup",
            Title: "Connect a local client",
            Description: "Configure a private connection and verify the client without sending device commands.",
            StartRoute: "/websocket-control",
            Steps:
            [
                new GuidedSetupStep("ws-key", "Protect the authentication key",
                    "Keep this key private. Generate a new one if needed and copy it to your trusted local client. Changing the key requires updating each client.",
                    "[data-guided-setup='ws-key']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("ws-save", "Apply the connection settings",
                    "Check the local port and startup preference. Save any changes before connecting. Saving restarts a running server and disconnects existing clients.",
                    "[data-guided-setup='ws-save']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("ws-start", "Check the server status",
                    "If the server is stopped, choose Start server. Wait for Listening before connecting a client on this computer.",
                    "[data-guided-setup='ws-start']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("ws-client", "Verify the client connection",
                    "Connect to the saved endpoint. Use the get_devices example below with your key to check authentication. The client count confirms an open connection.",
                    "[data-guided-setup='ws-client']", GuidedSetupNextMode.Manual)
            ])
    ];

    public IEnumerable<NavigationItem> GetNavigationItems() =>
    [
        new NavigationItem { Text = "WebSocket control", Href = "/websocket-control", Icon = "network", Order = 72 }
    ];
}
