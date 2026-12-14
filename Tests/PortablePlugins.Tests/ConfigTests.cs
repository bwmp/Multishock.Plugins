using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using MultiShock.PluginSdk;
using OBSIntegration.Services;
using ThroneIntegration.Services;
using VRChatOSC.Services;

namespace PortablePlugins.Tests;

public sealed class ConfigTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("multishock-plugins-");

    [Fact]
    public void SpeechDefaultsToBaseEnglishAndPreservesSavedModel()
    {
        var host = CreateHost();
        var settings = new SpeechToText.Services.SpeechToTextSettingsService(host);
        Assert.Equal("BaseEn", settings.WhisperModel);
        Assert.Equal("BaseEn", new SpeechToText.SpeechToTextPlugin().GetDefaultSettings()!["whisperModel"]);
        settings.WhisperModel = "TinyEn";
        Assert.Equal("TinyEn", new SpeechToText.Services.SpeechToTextSettingsService(host).WhisperModel);
        settings.WhisperModel = " ";
        Assert.Equal("BaseEn", settings.WhisperModel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObsUnloadStopsPendingHandshakeOrVersionRequest(bool identified)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var listener = new HttpListener();
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        await using var service = new ObsWebSocketService();
        var connect = service.ConnectAsync("127.0.0.1", port);
        var context = await listener.GetContextAsync().WaitAsync(timeout.Token);
        using var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
        if (identified)
        {
            await socket.SendAsync("""{"op":2,"d":{"negotiatedRpcVersion":1}}"""u8.ToArray().AsMemory(),
                WebSocketMessageType.Text, true, timeout.Token);
            var request = await socket.ReceiveAsync(new byte[2048].AsMemory(), timeout.Token);
            Assert.Equal(WebSocketMessageType.Text, request.MessageType);
            Assert.True(await connect.WaitAsync(timeout.Token));
        }

        await service.DisposeAsync().AsTask().WaitAsync(timeout.Token);
        Assert.Equal(identified, await connect);
        Assert.False(service.IsConnecting);
        Assert.False(service.IsConnected);
        Assert.False(await service.ConnectAsync("127.0.0.1", port));
    }

    [Fact]
    public async Task OscUnloadDrainsQueuedStartsAndReleasesTheReceivePort()
    {
        int port;
        using (var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            port = ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
        var settings = new VRChatOscSettingsService(CreateHost())
        {
            OscQueryEnabled = false,
            UseAnyAvailablePort = false,
            ReceivePort = port
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        for (var i = 0; i < 12; i++)
        {
            await using var manager = new VRChatOscConnectionManager(settings);
            var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            manager.ConnectionStateChanged += state => { if (state) connected.TrySetResult(); };
            await manager.StartAsync(timeout.Token);
            if (i % 2 == 0)
                await connected.Task.WaitAsync(timeout.Token);
            await manager.DisposeAsync().AsTask().WaitAsync(timeout.Token);
            Assert.False(manager.IsRunning);
            Assert.False(manager.IsConnected);
            using var rebound = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        }
    }

    [Fact]
    public void ObsLoadsAndUpdatesExistingConfig()
    {
        var host = CreateHost();
        File.WriteAllText(Path.Combine(_temp.FullName, "obs-config.json"),
            """{"Host":"obs.example","Port":4456,"Password":"fixture","AutoConnect":true}""");
        var services = new Services(new FakeSecureStorage());

        var settings = new ObsConfigService(host, services);
        Assert.Equal("obs.example", settings.Host);
        Assert.Equal(4456, settings.Port);
        Assert.Equal("fixture", settings.Password);
        Assert.True(settings.AutoConnect);

        settings.Port = 4457;
        Assert.Equal(4457, new ObsConfigService(host, services).Port);
        Assert.Equal("fixture", new ObsConfigService(host, services).Password);
    }

    [Fact]
    public void FailedObsSaveKeepsTheLastGoodSettingsAndCanBeRetried()
    {
        var host = CreateHost();
        var services = new Services(new FakeSecureStorage());
        var settings = new ObsConfigService(host, services);
        settings.SaveConnection("original", 4455, false);
        var path = Path.Combine(_temp.FullName, "obs-config.json");
        var backup = path + ".bak";
        File.Move(path, backup);
        Directory.CreateDirectory(path);

        var error = Record.Exception(() => settings.SaveConnection("changed", 4456, true));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal("original", settings.Host);
        Assert.Equal(4455, settings.Port);
        Assert.False(settings.AutoConnect);
        Assert.Single(_temp.GetFiles());

        Directory.Delete(path);
        File.Move(backup, path);
        settings.SaveConnection("changed", 4456, true);
        var reloaded = new ObsConfigService(host, services);
        Assert.Equal("changed", reloaded.Host);
        Assert.Equal(4456, reloaded.Port);
        Assert.True(reloaded.AutoConnect);
        Assert.Single(_temp.GetFiles());
    }

    [Fact]
    public void FailedOscSaveDoesNotPartiallyApplySettings()
    {
        var settings = new VRChatOscSettingsService(CreateHost());
        Directory.CreateDirectory(Path.Combine(_temp.FullName, "vrchat-osc-config.json"));
        var error = Record.Exception(() => settings.ApplySettings(new()
        {
            ["enabled"] = false,
            ["sendPort"] = 5000
        }));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.True(settings.Enabled);
        Assert.Equal(9000, settings.SendPort);
        Assert.Empty(_temp.GetFiles());
    }

    [Fact]
    public void ObsMovesSavedPasswordIntoSecureStorage()
    {
        var host = CreateHost();
        var configPath = Path.Combine(_temp.FullName, "obs-config.json");
        File.WriteAllText(configPath, """{"Host":"obs.example","Port":4456,"Password":"fixture"}""");
        var storage = new FakeSecureStorage();

        var settings = new ObsConfigService(host, new Services(storage));

        Assert.Equal("fixture", settings.Password);
        Assert.Null(settings.SecretsWarning);
        Assert.Equal("fixture", storage.Values["com.multishock.obsintegration/password"]);
        Assert.DoesNotContain("fixture", File.ReadAllText(configPath));
        Assert.Equal("obs.example", new ObsConfigService(host, new Services(storage)).Host);

        settings.Password = null;
        Assert.Empty(storage.Values);
    }

    [Fact]
    public void ThroneUsesDefaultsForInvalidJsonAndCanSaveNewSettings()
    {
        var host = CreateHost();
        File.WriteAllText(Path.Combine(_temp.FullName, "throne-config.json"), "{");

        var settings = new ThroneSettingsService(host, new Services(null));
        Assert.False(settings.Enabled);
        Assert.False(settings.HasConnection);
        Assert.Equal(0, settings.Cursor);

        settings.Enabled = true;
        settings.MarkHandled("11111111-1111-4111-8111-111111111111", 42);

        var reloaded = new ThroneSettingsService(host, new Services(null));
        Assert.True(reloaded.Enabled);
        Assert.Equal(42, reloaded.Cursor);
        Assert.True(reloaded.IsHandled("11111111-1111-4111-8111-111111111111"));
    }

    [Fact]
    public void OscUsesDefaultsForMissingConfigAndPreservesClamping()
    {
        var configPath = Path.Combine(_temp.FullName, "nested");
        var host = CreateHost(configPath);
        var settings = new VRChatOscSettingsService(host);
        Assert.Equal("127.0.0.1", settings.ReceiveBindHost);
        Assert.Equal(9000, settings.SendPort);

        settings.SendPort = 70000;

        Assert.Equal(65535, new VRChatOscSettingsService(host).SendPort);
    }

    [Fact]
    public void ThroneMovesSavedTokenIntoSecureStorage()
    {
        var host = CreateHost();
        var configPath = Path.Combine(_temp.FullName, "throne-config.json");
        File.WriteAllText(configPath, LegacyThroneConfig);
        var storage = new FakeSecureStorage();

        var settings = new ThroneSettingsService(host, new Services(storage));

        Assert.True(settings.HasConnection);
        Assert.Equal("legacy-token", settings.ClientToken);
        Assert.Equal("https://relay.example/hook", settings.WebhookUrl);
        Assert.Null(settings.SecretsWarning);
        Assert.Equal("legacy-token", storage.Values["com.multishock.throneintegration/client-token"]);
        Assert.DoesNotContain("legacy-token", File.ReadAllText(configPath));
        Assert.DoesNotContain("relay.example", File.ReadAllText(configPath));

        settings.ClearConnection();
        Assert.Empty(storage.Values);
    }

    [Fact]
    public void ThroneKeepsTokenInPlainFileWithWarningUntilSecureStorageIsAvailable()
    {
        var host = CreateHost();
        var fallbackPath = Path.Combine(_temp.FullName, "plaintext-secrets.json");
        File.WriteAllText(Path.Combine(_temp.FullName, "throne-config.json"), LegacyThroneConfig);

        var oldHost = new ThroneSettingsService(host, new Services(null));
        Assert.Equal("legacy-token", oldHost.ClientToken);
        Assert.NotNull(oldHost.SecretsWarning);
        Assert.Contains("legacy-token", File.ReadAllText(fallbackPath));

        var unavailable = new ThroneSettingsService(host, new Services(new FakeSecureStorage { UnavailableReason = "No keyring." }));
        Assert.StartsWith("No keyring.", unavailable.SecretsWarning);
        Assert.Equal("legacy-token", unavailable.ClientToken);

        var storage = new FakeSecureStorage();
        var available = new ThroneSettingsService(host, new Services(storage));
        Assert.Equal("legacy-token", available.ClientToken);
        Assert.Null(available.SecretsWarning);
        Assert.False(File.Exists(fallbackPath));
        Assert.Equal("legacy-token", storage.Values["com.multishock.throneintegration/client-token"]);
    }

    [Fact]
    public void ThroneKeepsSavedTokenWhenSecureStorageFails()
    {
        var host = CreateHost();
        var configPath = Path.Combine(_temp.FullName, "throne-config.json");
        File.WriteAllText(configPath, LegacyThroneConfig);

        var settings = new ThroneSettingsService(host, new Services(new FakeSecureStorage { FailWrites = true }));

        Assert.Contains("Keyring locked.", settings.SecretsWarning);
        Assert.Contains("legacy-token", File.ReadAllText(configPath));
    }

    private const string LegacyThroneConfig =
        """{"Enabled":true,"ConnectionId":"conn","ClientToken":"legacy-token","WebhookUrl":"https://relay.example/hook"}""";

    private sealed class Services(IPluginSecureStorage? storage) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(IPluginSecureStorage) ? storage : null;
    }

    private sealed class FakeSecureStorage : IPluginSecureStorage
    {
        public Dictionary<string, string> Values { get; } = [];
        public bool FailWrites { get; init; }
        public bool IsAvailable => UnavailableReason is null;
        public string? UnavailableReason { get; init; }

        public Task<string?> GetAsync(string pluginId, string name, CancellationToken cancellationToken = default) =>
            Task.FromResult(Values.GetValueOrDefault($"{pluginId}/{name}"));

        public Task SetAsync(string pluginId, string name, string value, CancellationToken cancellationToken = default)
        {
            if (FailWrites)
            {
                throw new PluginSecureStorageException("Keyring locked.");
            }

            Values[$"{pluginId}/{name}"] = value;
            return Task.CompletedTask;
        }

        public Task<bool> RemoveAsync(string pluginId, string name, CancellationToken cancellationToken = default) =>
            Task.FromResult(Values.Remove($"{pluginId}/{name}"));
    }

    private IPluginHost CreateHost(string? directory = null)
    {
        var host = DispatchProxy.Create<IPluginHost, PluginDataHost>();
        ((PluginDataHost)(object)host).Directory = directory ?? _temp.FullName;
        return host;
    }

    public void Dispose() => _temp.Delete(recursive: true);

    public class PluginDataHost : DispatchProxy
    {
        public string Directory { get; set; } = "";

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == nameof(IPluginHost.GetPluginDataPath)
                ? Directory
                : throw new NotSupportedException(targetMethod?.Name);
    }
}
