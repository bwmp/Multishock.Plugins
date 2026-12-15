using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MultiShock.PluginSdk;
using TwitchIntegration.Services;

namespace TwitchIntegration.Tests;

public sealed class ConfigPersistenceTests : IDisposable
{
    private readonly TwitchEventSubTests.TemporaryDirectory _temp = new();
    private string FilePath(string name) => Path.Combine(_temp.Path, name);

    private ServiceProvider Open()
    {
        var host = DispatchProxy.Create<IPluginHost, TwitchEventSubTests.HostProxy>();
        ((TwitchEventSubTests.HostProxy)host).DataPath = _temp.Path;
        var actions = DispatchProxy.Create<IDeviceActions, TwitchEventSubTests.HostProxy>();
        var services = new ServiceCollection().AddSingleton(host).AddSingleton(actions);
        new TwitchIntegrationPlugin().ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task UnreadableFilesAreReportedAndNeverOverwrittenBySettingsOrImports()
    {
        var originals = new Dictionary<string, string>
        {
            ["twitch-auth.json"] = "{",
            ["cheer-config.json"] = """{"Sections":[null]}""",
            ["subscription-config.json"] = """{"Sections":null}""",
            ["follow-config.json"] = "null",
            ["hype-train-config.json"] = """{"During":null}""",
            ["redeem-config.json"] = """{"Redeems":[null]}""",
            ["auto-messages.json"] = """{"Repeating":null}"""
        };
        foreach (var (file, contents) in originals)
            File.WriteAllText(FilePath(file), contents);

        await using var provider = Open();
        var auth = provider.GetRequiredService<TwitchAuthService>();
        var cheer = provider.GetRequiredService<CheerConfigService>();
        var subscriptions = provider.GetRequiredService<SubscriptionConfigService>();
        var follow = provider.GetRequiredService<FollowConfigService>();
        var hype = provider.GetRequiredService<HypeTrainConfigService>();
        var redeem = provider.GetRequiredService<RedeemConfigService>();
        var messages = provider.GetRequiredService<AutoMessageService>();
        Assert.Contains("twitch-auth.json", auth.ConfigError);
        Assert.Contains("cheer-config.json", cheer.ConfigError);
        Assert.Contains("subscription-config.json", subscriptions.ConfigError);
        Assert.Contains("follow-config.json", follow.ConfigError);
        Assert.Contains("hype-train-config.json", hype.ConfigError);
        Assert.Contains("redeem-config.json", redeem.ConfigError);
        Assert.Contains("auto-messages.json", messages.ConfigError);
        auth.AutoConnect = false;
        cheer.SetEnabled(false);
        subscriptions.SetEnabled(false);
        follow.SetEnabled(false);
        hype.SetEnabled(false);
        redeem.SetEnabled(false);
        messages.SetEnabled(false);

        File.WriteAllText(FilePath("legacy.json"), "{}");
        var import = await provider.GetRequiredService<LegacyTwitchImportService>().ImportAsync(FilePath("legacy.json"));
        Assert.False(import.Success);
        foreach (var (file, contents) in originals)
            Assert.Equal(contents, File.ReadAllText(FilePath(file)));
    }

    [Fact]
    public async Task FailedReplacementNotifiesCleansUpAndRecovers()
    {
        await using var provider = Open();
        var cheer = provider.GetRequiredService<CheerConfigService>();
        var path = FilePath("cheer-config.json");
        cheer.SetEnabled(false);
        using var after = JsonDocument.Parse(File.ReadAllText(path));
        Assert.False(after.RootElement.GetProperty("Enabled").GetBoolean());
        File.Delete(path);
        Directory.CreateDirectory(path);
        string? displayed = null;
        cheer.ConfigChanged += () => displayed = cheer.ConfigError;
        cheer.SetEnabled(true);
        Assert.Contains("Could not save cheer-config.json", displayed);
        Assert.Empty(Directory.GetFiles(_temp.Path));
        Directory.Delete(path);
        cheer.SetEnabled(true);
        Assert.Null(displayed);
        Assert.Single(Directory.GetFiles(_temp.Path));
        await using var reopened = Open();
        Assert.True(reopened.GetRequiredService<CheerConfigService>().Config.Enabled);
    }

    [Fact]
    public async Task LockedWindowsDestinationRetainsOriginalEvenWhenInPlaceWritesAreAllowed()
    {
        if (!OperatingSystem.IsWindows()) return;
        await using var provider = Open();
        var cheer = provider.GetRequiredService<CheerConfigService>();
        var path = FilePath("cheer-config.json");
        var original = File.ReadAllBytes(path);
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            cheer.SetEnabled(false);
            Assert.Contains("Could not save cheer-config.json", cheer.ConfigError);
            Assert.Equal(original, File.ReadAllBytes(path));
            Assert.Single(Directory.GetFiles(_temp.Path));
        }

        cheer.SaveConfig();
        Assert.Null(cheer.ConfigError);
        Assert.NotEqual(original, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task GeneratedJsonRoundTripsFollowersAndClampsMessageInterval()
    {
        File.WriteAllText(FilePath("follow-config.json"), """{"FetchFollowersOnStartup":false,"KnownFollowerIds":["1","2","2"]}""");
        File.WriteAllText(FilePath("auto-messages.json"), """{"Repeating":{"IntervalSeconds":1}}""");
        await using var provider = Open();
        var messages = provider.GetRequiredService<AutoMessageService>();
        var follow = provider.GetRequiredService<FollowConfigService>();
        Assert.Equal(2, follow.KnownFollowerCount);
        Assert.Equal(AutoMessageService.MinIntervalSeconds, messages.Config.Repeating.IntervalSeconds);
        follow.SetEnabled(false);
        messages.SetRepeatingTemplate("New text");

        await using var reopened = Open();
        var saved = reopened.GetRequiredService<FollowConfigService>();
        Assert.False(saved.Config.Enabled);
        Assert.Equal(2, saved.KnownFollowerCount);
        Assert.Equal("New text", reopened.GetRequiredService<AutoMessageService>().Config.Repeating.Template);
    }

    public void Dispose() => _temp.Dispose();
}
