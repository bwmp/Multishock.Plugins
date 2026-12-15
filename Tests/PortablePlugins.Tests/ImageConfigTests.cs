#if WINDOWS || LINUX
using System.Reflection;
using System.Text.Json;
using ImageDetection.Models;
using ImageDetection.Services;
using MultiShock.PluginSdk;

namespace PortablePlugins.Tests;

public sealed class ImageConfigTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory();
    private static readonly DateTime Marker = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private string ConfigPath => Path.Combine(_temp.FullName, "detection-config.json");

    private ImageConfigService Open()
    {
        var host = DispatchProxy.Create<IPluginHost, ConfigTests.PluginDataHost>();
        ((ConfigTests.PluginDataHost)host).Directory = _temp.FullName;
        return new ImageConfigService(host);
    }

    [Fact]
    public void GlobalChangesLeaveAllModulesAloneAndImageChangesOnlyWriteTheirModule()
    {
        var service = Open();
        var first = service.CreateModule("First");
        var second = service.CreateModule("Second");
        var firstPath = Path.Combine(service.GetModulePath(first.Id), "module.json");
        var secondPath = Path.Combine(service.GetModulePath(second.Id), "module.json");
        File.SetLastWriteTimeUtc(firstPath, Marker);
        File.SetLastWriteTimeUtc(secondPath, Marker);

        service.DebugMode = true;
        service.CaptureConfig = new CaptureConfig { SourceType = CaptureSourceType.Window };
        service.PickerHotkey = new HotkeyBinding();
        service.SetModuleEnabled(first.Id, first.Enabled);
        Assert.Equal(Marker, File.GetLastWriteTimeUtc(firstPath));
        Assert.Equal(Marker, File.GetLastWriteTimeUtc(secondPath));
        Assert.True(Open().DebugMode);
        using var settings = JsonDocument.Parse(File.ReadAllText(ConfigPath));
        Assert.Equal("Window", settings.RootElement.GetProperty("captureConfig").GetProperty("sourceType").GetString());

        var image = new DetectionImage
        {
            Id = "sample",
            FilePath = Path.Combine(service.GetModulePath(first.Id), "sample.png"),
            Region = new RegionConfig { CustomRegion = new ScreenRegion(1, 2, 3, 4) }
        };
        service.AddImage(first.Id, image);
        Assert.NotEqual(Marker, File.GetLastWriteTimeUtc(firstPath));
        Assert.Equal(Marker, File.GetLastWriteTimeUtc(secondPath));
        using var portable = JsonDocument.Parse(File.ReadAllText(firstPath));
        Assert.Equal("sample.png", portable.RootElement.GetProperty("images").GetProperty("sample").GetProperty("filePath").GetString());
        Assert.Equal(image.FilePath, Open().GetImage(first.Id, image.Id)?.FilePath);
        Assert.True(Path.IsPathRooted(image.FilePath));

        File.SetLastWriteTimeUtc(firstPath, Marker);
        service.StampLegacyRegionReferences(new Resolution(1920, 1080));
        Assert.NotEqual(Marker, File.GetLastWriteTimeUtc(firstPath));
        Assert.Equal(Marker, File.GetLastWriteTimeUtc(secondPath));
        Assert.Null(service.ConfigError);
        service.DeleteModule(first.Id);
        Assert.Equal(Marker, File.GetLastWriteTimeUtc(secondPath));
        Assert.Null(Open().GetModule(first.Id));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"modules":null}""")]
    [InlineData("""{"modules":{"one":null}}""")]
    public void UnreadableConfigSurvivesSubsequentChanges(string original)
    {
        File.WriteAllText(ConfigPath, original);
        var service = Open();
        Assert.Contains("detection-config.json", service.ConfigError);
        service.DebugMode = true;
        Assert.Contains("Could not load", service.ConfigError);
        Assert.Equal(original, File.ReadAllText(ConfigPath));
    }

    [Fact]
    public void BrokenModuleIsPreservedAndWarningClearsOnlyWhenThatModuleSaves()
    {
        var service = Open();
        var module = service.CreateModule("First");
        var path = Path.Combine(service.GetModulePath(module.Id), "module.json");
        File.WriteAllText(path, "{");
        service.SetModuleEnabled(module.Id, false);
        service.DebugMode = true;
        Assert.Contains("first/module.json", service.ConfigError);
        Assert.Equal("{", File.ReadAllText(path));
        Assert.False(Open().GetModule(module.Id)!.Enabled);

        File.Delete(path);
        service.SetModuleEnabled(module.Id, true);
        Assert.Null(service.ConfigError);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void FailedSavePreservesOriginalAndReportsUntilSuccessfulRetry()
    {
        var service = Open();
        var image = new DetectionImage { Id = "target" };
        var module = service.CreateModule("First");
        service.AddImage(module.Id, image);
        var original = File.ReadAllBytes(ConfigPath);
        image.Threshold = double.NaN;
        service.UpdateImage(module.Id, image);
        Assert.Contains("Could not save", service.ConfigError);
        Assert.Equal(original, File.ReadAllBytes(ConfigPath));
        image.Threshold = 0.9;
        service.UpdateImage(module.Id, image);
        Assert.Null(service.ConfigError);
        Assert.Equal(0.9, Open().GetImage(module.Id, image.Id)!.Threshold);
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
#endif
