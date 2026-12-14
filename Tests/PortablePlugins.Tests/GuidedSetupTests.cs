using Microsoft.AspNetCore.Components;
using MultiShock.PluginSdk;

namespace PortablePlugins.Tests;

public sealed class GuidedSetupTests
{
    [Theory]
    [InlineData(typeof(OBSIntegration.OBSIntegrationPlugin))]
    [InlineData(typeof(SpeechToText.SpeechToTextPlugin))]
    [InlineData(typeof(VRChatOSC.VRChatOSCPlugin))]
    [InlineData(typeof(WebSocketControl.WebSocketControlPlugin))]
    public void GuideStartsOnTheRegisteredPageAndTargetsItsControls(Type pluginType)
    {
        var plugin = Assert.IsAssignableFrom<IPlugin>(Activator.CreateInstance(pluginType));
        var provider = Assert.IsAssignableFrom<IPluginGuidedSetupProvider>(plugin);
        var navigation = Assert.IsAssignableFrom<IPluginRouteProvider>(plugin);
        var guide = Assert.Single(provider.GetGuidedSetups());
        Assert.Contains(navigation.GetNavigationItems(), item => item.Href == guide.StartRoute);

        var start = guide.WithPluginPrefix(plugin.Id).StartRoute;
        var page = pluginType.Assembly.GetTypes().Single(type => type.Name == "HomePage");
        Assert.Contains(page.GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>(),
            route => GuidedSetupRoute.Normalize(route.Template) == start);
        Assert.NotEmpty(guide.Steps);
        Assert.Equal(guide.Steps.Count, guide.Steps.DistinctBy(step => step.Id).Count());
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GuidePages", pluginType.Namespace!, "HomePage.razor"));
        foreach (var step in guide.Steps)
        {
            Assert.Equal($"[data-guided-setup='{step.Id}']", step.TargetSelector);
            Assert.Contains($"data-guided-setup=\"{step.Id}\"", source);
        }
    }
}
