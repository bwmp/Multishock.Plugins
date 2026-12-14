using System.Reflection;
using FanslyIntegration.Models;
using MultiShock.PluginSdk;
using MultiShock.Plugins.Shared;

namespace PortablePlugins.Tests;

public sealed class StreamActionTests
{
    [Fact]
    public async Task RoundRobinSkipsUnavailableTargetsAndTracksEachRuleIndependently()
    {
        var devices = DispatchProxy.Create<IDeviceActions, RecordingDevices>();
        var runner = new DeviceActionRunner(devices);
        List<string> targets = ["bad", "1:10", "1:11", "2:20"];

        foreach (var rule in new[] { "first", "second", "first", "first" })
            await runner.ExecuteAsync(rule, targets, SelectionMode.RoundRobin, "Beep", 1, 0.1, false);

        Assert.Equal([(1, 10), (1, 10), (2, 20), (1, 10)], ((RecordingDevices)devices).Calls);
    }

    public class RecordingDevices : DispatchProxy
    {
        public List<(int Device, int Target)> Calls { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IDeviceActions.IsShockerLoaded))
                return args is [1, 10] or [2, 20];
            if (targetMethod?.Name == nameof(IDeviceActions.PerformAction) &&
                args is [_, _, CommandType.Beep, _, IEnumerable<int> devices, IEnumerable<int> targets, ..])
            {
                Calls.Add((Assert.Single(devices), Assert.Single(targets)));
                return null;
            }

            throw new InvalidOperationException($"Unexpected call to {targetMethod?.Name}");
        }
    }
}
