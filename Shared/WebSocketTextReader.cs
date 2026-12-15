using System.Net.WebSockets;
using System.Text;

namespace MultiShock.Plugins.Shared;

internal sealed class WebSocketTextReader
{
    internal const int MaxMessageBytes = 1024 * 1024;
    private byte[] _buffer = new byte[16 * 1024];

    public async ValueTask<string?> ReadAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var length = 0;
        while (true)
        {
            // Allow an empty final fragment after exactly MaxMessageBytes.
            if (length == _buffer.Length)
                Array.Resize(ref _buffer, Math.Min(length * 2, MaxMessageBytes + 1));

            var result = await socket.ReceiveAsync(_buffer.AsMemory(length), cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
                return null;

            length += result.Count;
            if (result.MessageType != WebSocketMessageType.Text || length > MaxMessageBytes)
            {
                socket.Abort();
                throw new InvalidDataException(result.MessageType != WebSocketMessageType.Text
                    ? "Expected a WebSocket text message."
                    : $"WebSocket message exceeds {MaxMessageBytes} bytes.");
            }

            if (result.EndOfMessage)
                return Encoding.UTF8.GetString(_buffer, 0, length);
        }
    }
}
