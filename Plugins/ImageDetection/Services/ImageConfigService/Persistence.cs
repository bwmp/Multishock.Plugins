using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ImageDetection.Models;
using MultiShock.Plugins.Shared;

namespace ImageDetection.Services;

public partial class ImageConfigService
{
    private readonly Dictionary<string, string> _moduleErrors = [];
    private string? _scanError;

    public string? ConfigError
    {
        get
        {
            lock (_lock)
                return _configFile.Error ?? _scanError ?? _moduleErrors.Values.FirstOrDefault();
        }
    }

    private static bool HasValidImages(DetectionModule module) =>
        module != null && module.Images.Values.All(image => image != null);

    private void LoadConfig()
    {
        lock (_lock)
        {
            _state = _configFile.Load(static () => new ConfigState(),
                state => state.Modules.Values.All(HasValidImages));
            if (_configFile.LoadFailed) return;

            try
            {
                Directory.CreateDirectory(_modulesPath);
                ScanModulesFolder();
            }
            catch (Exception ex) when (PluginConfigFile.IsPersistenceError(ex))
            {
                _scanError = "Could not scan all image modules. Check the module folders and reload the plugin.";
            }
        }
    }

    private void SaveConfig(params ReadOnlySpan<string> changedModules)
    {
        lock (_lock)
        {
            _configFile.Save(_state);
            if (!_configFile.LoadFailed)
            {
                foreach (var moduleId in changedModules)
                    SaveModule(moduleId, _state.Modules[moduleId]);
            }
        }

        ConfigurationChanged?.Invoke();
    }

    private void SaveModule(string moduleId, DetectionModule module)
    {
        try
        {
            var path = Path.Combine(GetModulePath(moduleId), "module.json");
            var typeInfo = (JsonTypeInfo<DetectionModule>)JsonOptions.GetTypeInfo(typeof(DetectionModule));
            // The main config is authoritative, so a broken portable copy would otherwise go unnoticed.
            if (PluginConfigFile.Read(path, typeInfo) is { } existing && !HasValidImages(existing))
                throw new JsonException();

            PluginConfigFile.Save(path, CreatePortableModule(moduleId, module), typeInfo);
            _moduleErrors.Remove(moduleId);
        }
        catch (JsonException)
        {
            _moduleErrors[moduleId] = $"Could not read {moduleId}/module.json. Repair or move the file, then retry the module edit.";
        }
        catch (Exception ex) when (PluginConfigFile.IsPersistenceError(ex))
        {
            _moduleErrors[moduleId] = $"Could not update {moduleId}/module.json. Check the file and folder permissions, then retry the module edit.";
        }
    }

    private DetectionModule CreatePortableModule(string moduleId, DetectionModule module)
    {
        var portable = JsonSerializer.Deserialize<DetectionModule>(
            JsonSerializer.Serialize(module, JsonOptions), JsonOptions)!;

        foreach (var image in portable.Images.Values)
        {
            if (!string.IsNullOrEmpty(image.FilePath))
                image.FilePath = MakeRelativePath(moduleId, image.FilePath);
            if (!string.IsNullOrEmpty(image.Meter.RegionPreviewPath))
                image.Meter.RegionPreviewPath = MakeRelativePath(moduleId, image.Meter.RegionPreviewPath);
            if (!string.IsNullOrEmpty(image.Ocr.RegionPreviewPath))
                image.Ocr.RegionPreviewPath = MakeRelativePath(moduleId, image.Ocr.RegionPreviewPath);
        }

        return portable;
    }

    private void ScanModulesFolder()
    {
        if (!Directory.Exists(_modulesPath)) return;

        foreach (var moduleDir in Directory.GetDirectories(_modulesPath))
        {
            var moduleId = Path.GetFileName(moduleDir);

            if (!_state.Modules.ContainsKey(moduleId))
            {
                var newModule = new DetectionModule
                {
                    Id = moduleId,
                    Name = moduleId,
                    Enabled = true
                };
                _state.Modules[moduleId] = newModule;
            }

            var module = _state.Modules[moduleId];
            foreach (var imagePath in Directory.GetFiles(moduleDir, "*.png"))
            {
                var imageId = Path.GetFileName(imagePath);
                var legacyId = Path.GetFileNameWithoutExtension(imagePath);

                if (module.Images.TryGetValue(imageId, out var existingByFileName))
                {
                    if (module.Images.TryGetValue(legacyId, out var legacyDuplicate) && legacyId != imageId)
                    {
                        module.Images.Remove(imageId);
                        module.Images.Remove(legacyId);
                        legacyDuplicate.Id = imageId;
                        legacyDuplicate.FilePath = imagePath;
                        module.Images[imageId] = legacyDuplicate;
                        continue;
                    }

                    existingByFileName.FilePath = imagePath;
                    continue;
                }

                if (module.Images.TryGetValue(legacyId, out var legacyImage))
                {
                    module.Images.Remove(legacyId);
                    legacyImage.Id = imageId;
                    legacyImage.FilePath = imagePath;
                    module.Images[imageId] = legacyImage;
                    continue;
                }

                var existingByPath = module.Images.Values.FirstOrDefault(i =>
                    string.Equals(
                        Path.GetFullPath(i.FilePath),
                        Path.GetFullPath(imagePath),
                        StringComparison.OrdinalIgnoreCase));

                if (existingByPath != null)
                {
                    existingByPath.FilePath = imagePath;
                    continue;
                }

                var image = new DetectionImage
                {
                    Id = imageId,
                    Name = Path.GetFileNameWithoutExtension(imagePath),
                    FilePath = imagePath,
                    Enabled = true,
                    AlgorithmId = DefaultAlgorithmId
                };
                module.Images[imageId] = image;
            }
        }
    }

    private class ConfigState
    {
        public CaptureConfig CaptureConfig { get; set; } = new();
        public string DefaultAlgorithmId { get; set; } = "template-matching";
        public bool BackgroundDetectionEnabled { get; set; }
        public bool DebugMode { get; set; }
        public HotkeyBinding PickerHotkey { get; set; } = new();
        public Dictionary<string, DetectionModule> Modules { get; set; } = [];
    }
}
