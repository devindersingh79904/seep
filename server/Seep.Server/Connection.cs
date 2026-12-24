using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Seep.Core.Online;

namespace Seep.Server;

/// <summary>One phone. Messages wait in a short queue, so a slow phone never holds up a match; if it falls too far behind it is dropped.</summary>
public sealed class Connection(WebSocket socket, string address, int messagesPerSecond, TimeProvider time)
{
    private const int MaxRequest = 8 * 1024;
    private const int MaxQueue = 256;

    private readonly Channel<string> _outgoing = Channel.CreateBounded<string>(new BoundedChannelOptions(MaxQueue) { SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private readonly Limiter _limit = new(messagesPerSecond * 5, TimeSpan.FromSeconds(5), time);

    public string Address { get; } = address;

    /// <summary>Null until signed in.</summary>
    public string? AccountId { get; set; }

    public void Send(JsonObject message)
    {
        if (!_outgoing.Writer.TryWrite(message.ToString())) _outgoing.Writer.TryComplete();
    }

    /// <summary>Ends the connection after what is already queued was sent.</summary>
    public void Close() => _outgoing.Writer.TryComplete();

    public async Task Run(Action<JsonObject> handle, CancellationToken serverStops)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, serverStops);
        Task send = SendAll(stop.Token), receive = Receive(handle, stop.Token);
        await Task.WhenAny(send, receive);
        Close();
        // Give the queued last words, such as "signed out", a moment to leave.
        // Then wait for the phone to hang up as well: closing first could throw away what it has not read yet.
        await Task.WhenAny(Task.WhenAll(Quiet(send), Quiet(receive)), Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None));
        await _stop.CancelAsync();
        await Task.WhenAll(Quiet(send), Quiet(receive));
    }

    private static async Task Quiet(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException)
        {
            // The phone is gone; the hub already knows.
        }
    }

    private async Task SendAll(CancellationToken stop)
    {
        await foreach (string text in _outgoing.Reader.ReadAllAsync(stop))
            await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, stop);
        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, stop);
    }

    private async Task Receive(Action<JsonObject> handle, CancellationToken stop)
    {
        var buffer = new byte[MaxRequest];
        int length = 0;
        while (true)
        {
            ValueWebSocketReceiveResult part = await socket.ReceiveAsync(buffer.AsMemory(length), stop);
            length += part.Count;
            if (part.MessageType != WebSocketMessageType.Text || length == MaxRequest) return;
            if (!part.EndOfMessage) continue;
            if (!_limit.Allow("") || Json.Parse(Encoding.UTF8.GetString(buffer, 0, length)) is not { } request) return;
            length = 0;
            handle(request);
        }
    }
}
