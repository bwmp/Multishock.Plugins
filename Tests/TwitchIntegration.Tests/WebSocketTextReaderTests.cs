using System.Net.WebSockets;
using MultiShock.Plugins.Shared;

namespace TwitchIntegration.Tests;

public sealed class WebSocketTextReaderTests
{
    [Fact]
    public async Task SplitUnicodeAndEmptyMessagesStaySeparate()
    {
        using var stream = new MemoryStream();
        using var server = WebSocket.CreateFromStream(stream, true, null, Timeout.InfiniteTimeSpan);
        var text = "a🌙é"u8.ToArray();
        for (var i = 0; i < text.Length; i++)
            await server.SendAsync(text.AsMemory(i, 1), WebSocketMessageType.Text, i == text.Length - 1, default);
        await server.SendAsync(ReadOnlyMemory<byte>.Empty, WebSocketMessageType.Text, true, default);
        await server.SendAsync("partial"u8.ToArray().AsMemory(), WebSocketMessageType.Text, false, default);
        await server.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, default);

        stream.Position = 0;
        using var client = WebSocket.CreateFromStream(stream, false, null, Timeout.InfiniteTimeSpan);
        var reader = new WebSocketTextReader();
        Assert.Equal("a🌙é", await reader.ReadAsync(client, default));
        Assert.Equal("", await reader.ReadAsync(client, default));
        Assert.Null(await reader.ReadAsync(client, default));
    }

    [Fact]
    public async Task RejectsBinaryFramesEvenWhenTheyContainValidText()
    {
        using var stream = new MemoryStream();
        using var server = WebSocket.CreateFromStream(stream, true, null, Timeout.InfiniteTimeSpan);
        await server.SendAsync("{}"u8.ToArray().AsMemory(), WebSocketMessageType.Binary, true, default);
        stream.Position = 0;
        using var client = WebSocket.CreateFromStream(stream, false, null, Timeout.InfiniteTimeSpan);

        var reader = new WebSocketTextReader();
        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(client, default).AsTask());
        Assert.Equal(WebSocketState.Aborted, client.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task EnforcesByteLimitAcrossFragments(int extraBytes)
    {
        using var stream = new MemoryStream();
        using var server = WebSocket.CreateFromStream(stream, true, null, Timeout.InfiniteTimeSpan);
        var bytes = new byte[WebSocketTextReader.MaxMessageBytes];
        await server.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, false, default);
        await server.SendAsync(bytes.AsMemory(0, extraBytes), WebSocketMessageType.Text, true, default);

        stream.Position = 0;
        using var client = WebSocket.CreateFromStream(stream, false, null, Timeout.InfiniteTimeSpan);
        var reader = new WebSocketTextReader();
        if (extraBytes == 0)
        {
            var text = await reader.ReadAsync(client, default);
            Assert.Equal(bytes.Length, text?.Length);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(client, default).AsTask());
            Assert.Equal(WebSocketState.Aborted, client.State);
        }
    }
}
