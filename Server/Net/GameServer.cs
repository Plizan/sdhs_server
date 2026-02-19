using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Server.Game;
using Server.Protocol;

namespace Server.Net;

public sealed class GameServer : IAsyncDisposable
{
    private readonly IPAddress _host;
    private readonly int _port;
    private readonly int _tickRate;
    private readonly TcpListener _listener;
    private readonly RoomManager _rooms;
    private readonly ConcurrentDictionary<long, Session> _sessions = new();
    private readonly CancellationTokenSource _cts = new();
    private long _nextSessionId;

    public GameServer(IPAddress host, int port, int tickRate)
    {
        _host = host;
        _port = port;
        _tickRate = Math.Max(1, tickRate);
        _listener = new(_host, _port);
        _rooms = new();
    }

    public static async Task<int> RunAsync(string[] args)
    {
        string host = GetArg(args, "--host", "0.0.0.0");
        int port = GetArgInt(args, "--port", 7777);
        int tickRate = GetArgInt(args, "--tick", 20);

        var server = new GameServer(IPAddress.Parse(host), port, tickRate);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            server._cts.Cancel();
        };

        try
        {
            await server.RunAsync();
            return 0;
        }
        finally
        {
            await server.DisposeAsync();
        }
    }

    public async Task RunAsync()
    {
        _listener.Start();
        Console.WriteLine($"[START] Server listening on {_host}:{_port} (tick {_tickRate} Hz)");
        Console.WriteLine("[INFO] Press ENTER or Ctrl+C to stop server...");

        try
        {
            Task acceptTask = AcceptLoopAsync(_cts.Token);
            Task tickTask = TickLoopAsync(_cts.Token);
            Task inputTask = Task.Run(() =>
            {
                Console.ReadLine();
                _cts.Cancel();
            });

            await Task.WhenAny(acceptTask, tickTask, inputTask);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            Console.WriteLine("[STOP] Server shutting down...");
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(ct);
                long sessionId = Interlocked.Increment(ref _nextSessionId);
                var remoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
                Console.WriteLine($"[ACCEPT] Client#{sessionId} connected from {remoteEndPoint}");
                
                var session = new Session(sessionId, client, this);
                _sessions[sessionId] = session;
                session.Start();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] AcceptLoop: {ex.Message}");
        }
        finally
        {
            _listener.Stop();
        }
    }

    private async Task TickLoopAsync(CancellationToken ct)
    {
        TimeSpan interval = TimeSpan.FromSeconds(1.0 / _tickRate);
        using var timer = new PeriodicTimer(interval);
        ulong tick = 0;

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                tick++;
                _rooms.UpdateAndBroadcast(tick, (float)interval.TotalSeconds);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    internal void HandleMessage(Session session, ClientMessage message)
    {
        _rooms.HandleMessage(session, message);
    }

    internal void HandleDisconnect(Session session)
    {
        Console.WriteLine($"[DISCONNECT] Client#{session.Id} closed connection");
        _rooms.RemoveSession(session);
        _sessions.TryRemove(session.Id, out _);
    }

    private static string GetArg(string[] args, string name, string fallback)
    {
        string? match = args.FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase));
        if (match == null)
        {
            return fallback;
        }

        return match[(name.Length + 1)..];
    }

    private static int GetArgInt(string[] args, string name, int fallback)
    {
        string value = GetArg(args, name, fallback.ToString());
        return int.TryParse(value, out int result) ? result : fallback;
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _cts.Dispose();
        _listener.Stop();
        _listener.Dispose();
        await Task.CompletedTask;
    }
}
