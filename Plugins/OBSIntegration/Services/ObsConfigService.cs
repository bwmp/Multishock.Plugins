using System.Text.Json.Serialization;
using MultiShock.PluginSdk;
using MultiShock.Plugins.Shared;

namespace OBSIntegration.Services;

public partial class ObsConfigService
{
    [JsonSourceGenerationOptions(WriteIndented = true)]
    [JsonSerializable(typeof(ConfigState))]
    private partial class ConfigJson : JsonSerializerContext;

    private const string ConfigFileName = "obs-config.json";
    private const string PasswordSecret = "password";

    private readonly IPluginHost _pluginHost;
    private readonly string _configPath;
    private readonly PluginSecrets _secrets;

    private sealed record ConfigState
    {
        public string Host { get; set; } = "localhost";
        public int Port { get; set; } = 4455;
        // Only read to move a password saved by older versions into secure storage.
        public string? Password { get; set; }
        public bool AutoConnect { get; set; }
    }

    private ConfigState _state;

    public ObsConfigService(IPluginHost pluginHost, IServiceProvider services)
    {
        _pluginHost = pluginHost;
        _secrets = new PluginSecrets(services, pluginHost, OBSIntegrationPlugin.PluginId);
        var dataPath = _pluginHost.GetPluginDataPath(OBSIntegrationPlugin.PluginId);
        _configPath = Path.Combine(dataPath, ConfigFileName);
        _state = PluginConfigFile.LoadOrDefault(_configPath, ConfigJson.Default.ConfigState);

        if (_secrets.Import(PasswordSecret, _state.Password))
        {
            _state.Password = null;
            PluginConfigFile.Save(_configPath, _state, ConfigJson.Default.ConfigState);
        }
    }

    public void SaveConnection(string host, int port, bool autoConnect) =>
        Save(_state with { Host = host, Port = port, AutoConnect = autoConnect });

    private void Save(ConfigState state)
    {
        PluginConfigFile.Save(_configPath, state, ConfigJson.Default.ConfigState);
        _state = state;
    }

    public string Host
    {
        get => _state.Host;
        set => Save(_state with { Host = value });
    }

    public int Port
    {
        get => _state.Port;
        set => Save(_state with { Port = value });
    }

    public string? Password
    {
        get => _secrets.Get(PasswordSecret);
        set => _secrets.Set(PasswordSecret, value);
    }

    public string? SecretsWarning => _secrets.Warning;

    public bool AutoConnect
    {
        get => _state.AutoConnect;
        set => Save(_state with { AutoConnect = value });
    }
}
