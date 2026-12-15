using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using MultiShock.PluginSdk;
using MultiShock.PluginSdk.Components;
using OBSIntegration;
using OBSIntegration.Services;

namespace PortablePlugins.Tests;

public sealed class ObsSceneTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConnectUsesOneListResponseForScenesAndSelectionAndDisconnectStopsRefresh(bool serverDisconnect)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var listener = new HttpListener();
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();

        var directory = Directory.CreateTempSubdirectory("multishock-obs-");
        var host = DispatchProxy.Create<IPluginHost, ConfigTests.PluginDataHost>();
        ((ConfigTests.PluginDataHost)host).Directory = directory.FullName;
        var components = new Components();
        await using var provider = new ServiceCollection()
            .AddSingleton(host)
            .AddSingleton<IComponentActivator>(components)
            .AddSingleton<IJSRuntime, NoOpJsRuntime>()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton<ObsWebSocketService>()
            .AddSingleton<ObsConfigService>()
            .BuildServiceProvider();
        PluginServiceLocator.RegisterPlugin(OBSIntegrationPlugin.PluginId, provider);
        try
        {
            provider.GetRequiredService<ObsConfigService>().SaveConnection("127.0.0.1", port, false);
            await using var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance);
            var page = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<HomePage>(ParameterView.Empty));
            Task Click(string text) => renderer.Dispatcher.InvokeAsync(() => components.Buttons.Last(b => b.Text == text).OnClick.InvokeAsync());

            var connect = Click("Connect");
            var context = await listener.GetContextAsync().WaitAsync(timeout.Token);
            using var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
            await socket.SendAsync("""{"op":2,"d":{"negotiatedRpcVersion":1}}"""u8.ToArray().AsMemory(),
                WebSocketMessageType.Text, true, timeout.Token);
            var requests = new List<string>();
            for (var i = 0; i < 2; i++)
            {
                var data = await ReadRequest(socket, timeout.Token);
                var requestType = data.GetProperty("requestType").GetString()!;
                requests.Add(requestType);
                await Respond(socket, data, timeout.Token);
            }
            Assert.Equal(["GetSceneList", "GetVersion"], requests.Order());
            await connect.WaitAsync(timeout.Token);
            while (!(await renderer.Dispatcher.InvokeAsync(page.ToHtmlString)).Contains("aria-pressed=\"true\"", StringComparison.Ordinal))
                await Task.Delay(10, timeout.Token);
            Assert.Contains("Studio", await renderer.Dispatcher.InvokeAsync(page.ToHtmlString));

            // A request sent after the connect click completes must be next on the wire.
            var service = provider.GetRequiredService<ObsWebSocketService>();
            var probeRequest = service.SendRequestAsync("GetStats", cancellationToken: timeout.Token);
            var probeData = await ReadRequest(socket, timeout.Token);
            Assert.Equal("GetStats", probeData.GetProperty("requestType").GetString());
            await Respond(socket, probeData, timeout.Token);
            Assert.NotNull(await probeRequest.WaitAsync(timeout.Token));

            var refresh = Click("Refresh");
            var next = await ReadRequest(socket, timeout.Token);
            Assert.Equal("GetSceneList", next.GetProperty("requestType").GetString());
            if (serverDisconnect)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
            else
                await Click("Disconnect").WaitAsync(timeout.Token);
            await refresh.WaitAsync(timeout.Token);
            Assert.DoesNotContain("aria-pressed=\"true\"", await renderer.Dispatcher.InvokeAsync(page.ToHtmlString));
        }
        finally
        {
            PluginServiceLocator.UnregisterPlugin(OBSIntegrationPlugin.PluginId);
            directory.Delete(recursive: true);
        }
    }

    private static async Task Respond(WebSocket socket, JsonElement request, CancellationToken token)
    {
        var requestType = request.GetProperty("requestType").GetString();
        var response = JsonSerializer.SerializeToUtf8Bytes(new
        {
            op = 7,
            d = new
            {
                requestType,
                requestId = request.GetProperty("requestId").GetString(),
                requestStatus = new { result = true, code = 100 },
                responseData = requestType == "GetSceneList"
                    ? new { currentProgramSceneName = "Studio", scenes = new[] { new { sceneName = "Studio" } } }
                    : null
            }
        });
        await socket.SendAsync(response.AsMemory(), WebSocketMessageType.Text, true, token);
    }

    private static async Task<JsonElement> ReadRequest(WebSocket socket, CancellationToken token)
    {
        var buffer = new byte[2048];
        var result = await socket.ReceiveAsync(buffer.AsMemory(), token);
        Assert.True(result.EndOfMessage);
        using var json = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
        return json.RootElement.GetProperty("d").Clone();
    }

    private sealed class Components : IComponentActivator
    {
        public List<Button> Buttons { get; } = [];

        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            if (component is Button button)
                Buttons.Add(button);
            return component;
        }
    }

    private sealed class NoOpJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }
}
