using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MultiShock.PluginSdk;
using MultiShock.PluginSdk.Flow;
using SpeechToText.Components.Config;
using SpeechToText.Nodes;
using SpeechToText.Services;

namespace SpeechToText;

/// <summary>
/// Continuous speech recognition with sentence and word triggers.
/// </summary>
public class SpeechToTextPlugin : IPlugin, IConfigurablePlugin, IPluginRouteProvider, IPluginWithStyles, IFlowNodeProvider, IPluginGuidedSetupProvider
{
    public const string PluginId = "com.multishock.speechtotext";

    public string Id => PluginId;

    public string Name => "Speech to text";

    public string Version => BuildStamp.Version;

    public string Description => "Use recognized words and sentences to trigger flows.";

    private SpeechToTextSettingsService? _settingsService;
    private SpeechRecognitionService? _recognitionService;
    private static ILogger? _logger;

    internal static ILogger? Logger => _logger;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<SpeechToTextSettingsService>();
        services.AddSingleton<SpeechRecognitionService>();
        services.AddSingleton<SpeechToTextTriggerManager>();
    }

    public void Initialize(IServiceProvider sp)
    {
        var host = sp.GetService(typeof(IPluginHost)) as IPluginHost;

        _logger = host?.CreateLogger("SpeechToText.Plugin");
        _logger?.LogInformation("SpeechToText plugin initialized");

        _settingsService = sp.GetService(typeof(SpeechToTextSettingsService)) as SpeechToTextSettingsService;
        _recognitionService = sp.GetService(typeof(SpeechRecognitionService)) as SpeechRecognitionService;

        _ = sp.GetService(typeof(SpeechToTextTriggerManager)) as SpeechToTextTriggerManager;

        if (_settingsService != null &&
            _recognitionService != null &&
            _settingsService.AutoStartListening)
        {
            _ = _recognitionService.StartListeningAsync();
        }
    }

    public Type? GetConfigurationComponentType() => typeof(PluginConfigComponent);

    public Dictionary<string, object?>? GetDefaultSettings() => new()
    {
        ["autoStartListening"] = false,
        ["culture"] = "en-US",
        ["minimumConfidence"] = 0.1,
        ["autoRestartOnFailure"] = true,
        ["restartDelayMs"] = 2000,
        ["whisperModel"] = SpeechToTextSettingsService.DefaultWhisperModel,
        ["whisperModelPath"] = "",
        ["downloadModelIfMissing"] = true,
        ["segmentDurationMs"] = 3500,
        ["silenceEnergyThreshold"] = 0.0015,
        ["useDefaultMicrophone"] = true,
        ["microphoneDeviceNumber"] = 0,
    };

    public void OnConfigurationChanged(Dictionary<string, object?> settings)
    {
        if (_settingsService == null || _recognitionService == null)
        {
            return;
        }

        _settingsService.ApplySettings(settings);
        _ = ApplyRuntimeConfigurationAsync();
    }

    private async Task ApplyRuntimeConfigurationAsync()
    {
        if (_settingsService == null || _recognitionService == null)
        {
            return;
        }

        if (_settingsService.AutoStartListening)
        {
            await _recognitionService.StartListeningAsync();
        }
    }

    public string GetStylesheet() => "";

    public string? GetStylesheetId() => "speechtotext-styles";

    public IEnumerable<GuidedSetupDefinition> GetGuidedSetups() =>
    [
        new GuidedSetupDefinition(
            Id: "speechtotext-setup",
            Title: "Set up speech recognition",
            Description: "Check microphone input and recognize a test phrase.",
            StartRoute: "/speechtotext",
            Steps:
            [
                new GuidedSetupStep("speech-start", "Start listening",
                    "Choose Start when you are ready to use your microphone. The first start may download a Whisper model. Settings lets you choose a model or supply a local file.",
                    "[data-guided-setup='speech-start']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("speech-level", "Check the microphone",
                    "Speak normally and watch the input level. If it stays at zero, check your microphone settings. Linux uses the system default input and requires parec.",
                    "[data-guided-setup='speech-level']", GuidedSetupNextMode.Manual),
                new GuidedSetupStep("speech-sentences", "Verify a phrase",
                    "Say a short phrase and pause. Check the transcript and confidence here before using the phrase in a flow. Choose Stop to finish listening.",
                    "[data-guided-setup='speech-sentences']", GuidedSetupNextMode.Manual)
            ])
    ];

    public IEnumerable<NavigationItem> GetNavigationItems() =>
    [
        new NavigationItem
        {
            Text = "Speech to text",
            Href = "/speechtotext",
            Icon = "mic",
            Order = 50
        }
    ];

    public IEnumerable<IFlowNode> GetNodeTypes()
    {
        yield return new SentenceRecognizedTriggerNode();
        yield return new WordRecognizedTriggerNode();
    }
}
