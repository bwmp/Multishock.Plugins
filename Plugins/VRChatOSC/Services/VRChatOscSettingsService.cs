using System.Text.Json;
using System.Text.Json.Serialization;
using MultiShock.PluginSdk;
using MultiShock.Plugins.Shared;

namespace VRChatOSC.Services;

public partial class VRChatOscSettingsService
{
    [JsonSourceGenerationOptions(WriteIndented = true)]
    [JsonSerializable(typeof(ConfigState))]
    private partial class ConfigJson : JsonSerializerContext;

    private const string ConfigFileName = "vrchat-osc-config.json";

    private readonly string _configPath;

    private sealed record ConfigState
    {
        public bool Enabled { get; set; } = true;

        public bool AutoStart { get; set; } = true;

        public bool UseAnyAvailablePort { get; set; } = true;

        public bool OscQueryEnabled { get; set; } = true;

        public bool PreferOscQueryDiscoveredEndpoint { get; set; } = true;

        public string OscQueryClientName { get; set; } = "VRChat-Client";

        public int OscQueryRefreshIntervalMs { get; set; } = 2500;

        public string RemoteHost { get; set; } = "127.0.0.1";

        public int SendPort { get; set; } = 9000;

        public string ReceiveBindHost { get; set; } = "127.0.0.1";

        public int ReceivePort { get; set; } = 9001;

        public int ReconnectDelayMs { get; set; } = 2000;

        public int ReceiveBufferSize { get; set; } = 8192;
    }

    private ConfigState _state;

    public VRChatOscSettingsService(IPluginHost pluginHost)
    {
        var dataPath = pluginHost.GetPluginDataPath(VRChatOSCPlugin.PluginId);
        _configPath = Path.Combine(dataPath, ConfigFileName);
        _state = PluginConfigFile.LoadOrDefault(_configPath, ConfigJson.Default.ConfigState);
    }

    public bool Enabled
    {
        get => _state.Enabled;
        set => Save(_state with { Enabled = value });
    }

    public bool AutoStart
    {
        get => _state.AutoStart;
        set => Save(_state with { AutoStart = value });
    }

    public string RemoteHost
    {
        get => string.IsNullOrWhiteSpace(_state.RemoteHost) ? "127.0.0.1" : _state.RemoteHost;
        set => Save(_state with { RemoteHost = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim() });
    }

    public bool UseAnyAvailablePort
    {
        get => _state.UseAnyAvailablePort;
        set => Save(_state with { UseAnyAvailablePort = value });
    }

    public bool OscQueryEnabled
    {
        get => _state.OscQueryEnabled;
        set => Save(_state with { OscQueryEnabled = value });
    }

    public bool PreferOscQueryDiscoveredEndpoint
    {
        get => _state.PreferOscQueryDiscoveredEndpoint;
        set => Save(_state with { PreferOscQueryDiscoveredEndpoint = value });
    }

    public string OscQueryClientName
    {
        get => string.IsNullOrWhiteSpace(_state.OscQueryClientName) ? "VRChat-Client" : _state.OscQueryClientName;
        set => Save(_state with { OscQueryClientName = string.IsNullOrWhiteSpace(value) ? "VRChat-Client" : value.Trim() });
    }

    public int OscQueryRefreshIntervalMs
    {
        get => Math.Clamp(_state.OscQueryRefreshIntervalMs, 500, 30000);
        set => Save(_state with { OscQueryRefreshIntervalMs = Math.Clamp(value, 500, 30000) });
    }

    public int SendPort
    {
        get => Math.Clamp(_state.SendPort, 1, 65535);
        set => Save(_state with { SendPort = Math.Clamp(value, 1, 65535) });
    }

    public string ReceiveBindHost
    {
        get => string.IsNullOrWhiteSpace(_state.ReceiveBindHost) ? "127.0.0.1" : _state.ReceiveBindHost;
        set => Save(_state with { ReceiveBindHost = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim() });
    }

    public int ReceivePort
    {
        get => Math.Clamp(_state.ReceivePort, 1, 65535);
        set => Save(_state with { ReceivePort = Math.Clamp(value, 1, 65535) });
    }

    public int ReconnectDelayMs
    {
        get => Math.Clamp(_state.ReconnectDelayMs, 250, 30000);
        set => Save(_state with { ReconnectDelayMs = Math.Clamp(value, 250, 30000) });
    }

    public int ReceiveBufferSize
    {
        get => Math.Clamp(_state.ReceiveBufferSize, 256, 65535);
        set => Save(_state with { ReceiveBufferSize = Math.Clamp(value, 256, 65535) });
    }

    public void ApplySettings(Dictionary<string, object?> settings)
    {
        var state = _state with { };
        if (TryGetValue(settings, "enabled", out bool enabled))
        {
            state.Enabled = enabled;
        }

        if (TryGetValue(settings, "autoStart", out bool autoStart))
        {
            state.AutoStart = autoStart;
        }

        if (TryGetValue(settings, "useAnyAvailablePort", out bool useAnyAvailablePort))
        {
            state.UseAnyAvailablePort = useAnyAvailablePort;
        }

        if (TryGetValue(settings, "oscQueryEnabled", out bool oscQueryEnabled))
        {
            state.OscQueryEnabled = oscQueryEnabled;
        }

        if (TryGetValue(settings, "preferOscQueryDiscoveredEndpoint", out bool preferOscQueryDiscoveredEndpoint))
        {
            state.PreferOscQueryDiscoveredEndpoint = preferOscQueryDiscoveredEndpoint;
        }

        if (TryGetValue(settings, "oscQueryClientName", out string? oscQueryClientName) && !string.IsNullOrWhiteSpace(oscQueryClientName))
        {
            state.OscQueryClientName = oscQueryClientName.Trim();
        }

        if (TryGetValue(settings, "oscQueryRefreshIntervalMs", out int oscQueryRefreshIntervalMs))
        {
            state.OscQueryRefreshIntervalMs = Math.Clamp(oscQueryRefreshIntervalMs, 500, 30000);
        }

        if (TryGetValue(settings, "remoteHost", out string? remoteHost) && !string.IsNullOrWhiteSpace(remoteHost))
        {
            state.RemoteHost = remoteHost.Trim();
        }

        if (TryGetValue(settings, "sendPort", out int sendPort))
        {
            state.SendPort = Math.Clamp(sendPort, 1, 65535);
        }

        if (TryGetValue(settings, "receiveBindHost", out string? receiveBindHost) && !string.IsNullOrWhiteSpace(receiveBindHost))
        {
            state.ReceiveBindHost = receiveBindHost.Trim();
        }

        if (TryGetValue(settings, "receivePort", out int receivePort))
        {
            state.ReceivePort = Math.Clamp(receivePort, 1, 65535);
        }

        if (TryGetValue(settings, "reconnectDelayMs", out int reconnectDelayMs))
        {
            state.ReconnectDelayMs = Math.Clamp(reconnectDelayMs, 250, 30000);
        }

        if (TryGetValue(settings, "receiveBufferSize", out int receiveBufferSize))
        {
            state.ReceiveBufferSize = Math.Clamp(receiveBufferSize, 256, 65535);
        }

        Save(state);
    }

    private void Save(ConfigState state)
    {
        PluginConfigFile.Save(_configPath, state, ConfigJson.Default.ConfigState);
        _state = state;
    }

    private static bool TryGetValue<T>(IReadOnlyDictionary<string, object?> settings, string key, out T value)
    {
        if (!settings.TryGetValue(key, out var rawValue) || rawValue is null)
        {
            value = default!;
            return false;
        }

        try
        {
            if (rawValue is T typed)
            {
                value = typed;
                return true;
            }

            if (rawValue is JsonElement element)
            {
                value = element.Deserialize<T>()!;
                return value is not null;
            }

            value = (T)Convert.ChangeType(rawValue, typeof(T));
            return true;
        }
        catch
        {
            value = default!;
            return false;
        }
    }
}
