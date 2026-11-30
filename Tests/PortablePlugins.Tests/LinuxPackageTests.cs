using System.IO.Compression;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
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

    [LinuxPackageFact]
    public void AllPublishedLinuxPackagesLoadAndRegisterTheirServices()
    {
        var directory = Environment.GetEnvironmentVariable("LINUX_PLUGIN_PACKAGE_DIR")!;
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "plugin-index.linux-x64.json")));
        var plugins = index.RootElement.GetProperty("plugins").EnumerateArray().ToArray();
        Assert.Equal(7, plugins.Length);
        foreach (var item in plugins)
        {
            var fileName = new Uri(item.GetProperty("downloadUrl").GetString()!).Segments[^1];
            using var archive = ZipFile.OpenRead(Path.Combine(directory, fileName));
            using var manifest = JsonDocument.Parse(archive.GetEntry("plugin.json")!.Open());
            Assert.Equal("linux-x64", Assert.Single(manifest.RootElement.GetProperty("platforms").EnumerateArray()).GetString());
            var context = new AssemblyLoadContext(fileName, isCollectible: true);
            context.Resolving += (loader, name) => Load(loader, archive.GetEntry($"{name.Name}.dll"));
            try
            {
                var assembly = Load(context, archive.GetEntry(manifest.RootElement.GetProperty("entryPoint").GetString()!))!;
                var type = Assert.Single(assembly.GetTypes(), t => !t.IsAbstract && typeof(IPlugin).IsAssignableFrom(t));
                var plugin = Assert.IsAssignableFrom<IPlugin>(Activator.CreateInstance(type));
                Assert.Equal(item.GetProperty("id").GetString(), plugin.Id);
                var services = new ServiceCollection();
                plugin.ConfigureServices(services);
                using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            }
            finally
            {
                context.Unload();
            }
        }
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

    public sealed class LinuxPackageFactAttribute : FactAttribute
    {
        public LinuxPackageFactAttribute()
        {
            if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LINUX_PLUGIN_PACKAGE_DIR")))
                Skip = "Set LINUX_PLUGIN_PACKAGE_DIR to the Linux release package directory on Linux.";
        }
    }
}
