using System.IO;
using System.Net.Sockets;
using System.Threading.Channels;
using Server.Protocol;

namespace Server.Net;

public sealed class Session
{
    private readonly TcpClient _client;
    private readonly GameServer _server;
    private readonly Channel<ServerMessage> _sendQueue;
    private readonly CancellationTokenSource _cts = new();

    public Session(long id, TcpClient client, GameServer server)
    {
        Id = id;
        _client = client;
        _server = server;
        _sendQueue = Channel.CreateUnbounded<ServerMessage>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
    }

    public long Id { get; }

    public void Start()
    {
        _ = Task.Run(RunAsync);
    }

    public ValueTask SendAsync(ServerMessage message)
    {
        return _sendQueue.Writer.WriteAsync(message, _cts.Token);
    }

    private async Task RunAsync()
    {
        using NetworkStream stream = _client.GetStream();
        Task readTask = ReadLoopAsync(stream);
        Task writeTask = WriteLoopAsync(stream);

        await Task.WhenAny(readTask, writeTask);
        _cts.Cancel();
        _client.Close();
        _server.HandleDisconnect(this);
    }

    private async Task ReadLoopAsync(NetworkStream stream)
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                ClientMessage? message = await JsonRpc.ReadClientMessageAsync(stream, _cts.Token);
                if (message == null)
                {
                    break;
                }

                _server.HandleMessage(this, message);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            Console.WriteLine($"[ERROR] Client#{Id} read error: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Client#{Id} unexpected error: {ex.Message}");
        }
    }

    private async Task WriteLoopAsync(NetworkStream stream)
    {
        try
        {
            while (await _sendQueue.Reader.WaitToReadAsync(_cts.Token))
            {
                while (_sendQueue.Reader.TryRead(out ServerMessage? message))
                {
                    await JsonRpc.WriteAsync(stream, message, _cts.Token);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            Console.WriteLine($"[ERROR] Client#{Id} write error: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Client#{Id} unexpected error: {ex.Message}");
        }
    }
}
