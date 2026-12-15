using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MultiShock.PluginSdk;

namespace PortablePlugins.Tests;

public sealed class LinuxPackageTests
{
#if LINUX
    [Fact]
    public void SpeechRecognitionNativeRuntimeLoadsWithoutAModelOrMicrophone()
    {
        Assert.False(string.IsNullOrWhiteSpace(Whisper.net.WhisperFactory.GetRuntimeInfo()));
    }

    [Fact]
    public void ImageDetectionNativeRuntimeCanProcessAnImage()
    {
        using var image = new Emgu.CV.Mat(4, 4, Emgu.CV.CvEnum.DepthType.Cv8U, 1);
        image.SetTo(new Emgu.CV.Structure.MCvScalar(255));
        Assert.Equal(16, Emgu.CV.CvInvoke.CountNonZero(image));
    }
#endif

    private static string PackageDirectoryVariable => OperatingSystem.IsWindows()
        ? "WINDOWS_PLUGIN_PACKAGE_DIR" : "LINUX_PLUGIN_PACKAGE_DIR";

    [ReleasePackageFact]
    public async Task ReleasePackagesRegisterAndManagedPluginsCanBeStoppedAndReloaded()
    {
        var directory = Environment.GetEnvironmentVariable(PackageDirectoryVariable)!;
        var platform = OperatingSystem.IsWindows() ? "win-x64" : "linux-x64";
        var indexName = OperatingSystem.IsWindows() ? "plugin-index.json" : "plugin-index.linux-x64.json";
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, indexName)));
        var plugins = index.RootElement.GetProperty("plugins").EnumerateArray().ToArray();
        Assert.Equal(OperatingSystem.IsWindows() ? 9 : 7, plugins.Length);
        var retired = new List<(string EntryPoint, WeakReference Assembly)>();
        foreach (var item in plugins)
        {
            var fileName = new Uri(item.GetProperty("downloadUrl").GetString()!).Segments[^1];
            using var archive = ZipFile.OpenRead(Path.Combine(directory, fileName));
            using var manifest = JsonDocument.Parse(archive.GetEntry("plugin.json")!.Open());
            var entryPoint = manifest.RootElement.GetProperty("entryPoint").GetString()!;
            var reloadable = entryPoint is not ("SpeechToText.dll" or "ImageDetection.dll" or "SteamVROverlay.dll");
            Assert.Equal(reloadable, manifest.RootElement.GetProperty("hotReload").GetBoolean());
            Assert.Equal(platform, Assert.Single(manifest.RootElement.GetProperty("platforms").EnumerateArray()).GetString());
            var temp = Directory.CreateTempSubdirectory("multishock-release-");
            try
            {
                // Keep automatic listeners and discovery off for the packaged plugin smoke test.
                File.WriteAllText(Path.Combine(temp.FullName, "vrchat-osc-config.json"), """{"Enabled":false}""");
                File.WriteAllText(Path.Combine(temp.FullName, "settings.json"), """{"Enabled":false,"Port":8765,"AuthKey":"fixture"}""");
                for (int i = 0; i < (reloadable ? 2 : 1); i++)
                {
                    var reference = await LoadPackageAsync(item, archive, entryPoint, temp.FullName, reloadable);
                    if (reference != null)
                        retired.Add((entryPoint, reference));
                }
            }
            finally
            {
                temp.Delete(recursive: true);
            }
        }

        // Unload is cooperative. Let completed async continuations return before checking for roots.
        for (var attempt = 0; attempt < 10 && retired.Any(item => item.Assembly.IsAlive); attempt++)
        {
            await Task.Delay(50);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        Assert.Empty(retired.Where(item => item.Assembly.IsAlive).Select(item => item.EntryPoint));
    }

    private static async Task<WeakReference?> LoadPackageAsync(JsonElement item, ZipArchive archive, string entryPoint,
        string directory, bool reloadable)
    {
        var context = new AssemblyLoadContext(entryPoint, isCollectible: true);
        context.Resolving += (loader, name) => Load(loader, archive.GetEntry($"{name.Name}.dll"));
        try
        {
            var assembly = Load(context, archive.GetEntry(entryPoint))!;
            var type = Assert.Single(assembly.GetTypes(), t => !t.IsAbstract && typeof(IPlugin).IsAssignableFrom(t));
            var plugin = Assert.IsAssignableFrom<IPlugin>(Activator.CreateInstance(type));
            Assert.Equal(item.GetProperty("id").GetString(), plugin.Id);
            var host = DispatchProxy.Create<IPluginHost, OfflineHost>();
            ((OfflineHost)host).Directory = directory;
            var services = new ServiceCollection();
            services.AddSingleton(host);
            services.AddSingleton(DispatchProxy.Create<IDeviceActions, OfflineHost>());
            plugin.ConfigureServices(services);
            await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            if (!reloadable)
                return null;
            plugin.Initialize(provider);
            if (plugin is IReloadablePlugin legacy)
                legacy.OnUnloading();
            if (plugin is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync();
            else if (plugin is IDisposable disposable)
                disposable.Dispose();
            return new WeakReference(assembly);
        }
        finally
        {
            context.Unload();
        }
    }

    public class OfflineHost : DispatchProxy
    {
        public string Directory { get; set; } = "";

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            nameof(IPluginHost.GetPluginDataPath) => Directory,
            nameof(IPluginHost.CreateLogger) => NullLogger.Instance,
            _ => throw new NotSupportedException(targetMethod?.Name)
        };
    }

    private static System.Reflection.Assembly? Load(AssemblyLoadContext loader, ZipArchiveEntry? entry)
    {
        if (entry is null)
            return null;
        using var stream = entry.Open();
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        bytes.Position = 0;
        return loader.LoadFromStream(bytes);
    }

    public sealed class ReleasePackageFactAttribute : FactAttribute
    {
        public ReleasePackageFactAttribute()
        {
            if ((!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows()) ||
                string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PackageDirectoryVariable)))
                Skip = $"Set {PackageDirectoryVariable} to the release package directory.";
        }
    }
}
