using System.Net.Sockets;
using System.Text.Json;
using Server.Net;
using Server.Protocol;

namespace Server.Client;

public static class ClientRunner
{
    public static async Task<int> RunAsync(string[] args)
    {
        string host = GetArg(args, "--host", "127.0.0.1");
        int port = GetArgInt(args, "--port", 7777);
        string name = GetArg(args, "--name", "Player");
        bool once = args.Any(a => a.Equals("--once", StringComparison.OrdinalIgnoreCase));

        using var client = new TcpClient();
        await client.ConnectAsync(host, port);
        using NetworkStream stream = client.GetStream();

        await JsonRpc.WriteAsync(stream, new JoinRequest(name), CancellationToken.None);
        await JsonRpc.WriteAsync(stream, new PingMessage(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), CancellationToken.None);

        if (once)
        {
            await ReadSomeAsync(stream, 3, CancellationToken.None);
            return 0;
        }

        using var cts = new CancellationTokenSource();
        Task readTask = Task.Run(() => ReadLoopAsync(stream, cts.Token));
        Task inputTask = Task.Run(() => InputLoopAsync(stream, cts.Token));

        Console.WriteLine("Press ENTER to stop client...");
        Console.ReadLine();
        cts.Cancel();

        await Task.WhenAny(readTask, inputTask);
        return 0;
    }

    private static async Task InputLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        float angle = 0f;
        while (!ct.IsCancellationRequested)
        {
            angle += 0.2f;
            var input = new PlayerInput(MathF.Cos(angle), MathF.Sin(angle));

            await JsonRpc.WriteAsync(stream, input, ct);
            await Task.Delay(100, ct);
        }
    }

    private static async Task ReadLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            ServerMessage? message = await JsonRpc.ReadServerMessageAsync(stream, ct);
            if (message == null)
            {
                break;
            }

            Console.WriteLine($"[Server] {Describe(message)}");
        }
    }

    private static async Task ReadSomeAsync(NetworkStream stream, int count, CancellationToken ct)
    {
        for (int i = 0; i < count; i++)
        {
            ServerMessage? message = await JsonRpc.ReadServerMessageAsync(stream, ct);
            if (message == null)
            {
                break;
            }

            Console.WriteLine($"[Server] {Describe(message)}");
        }
    }

    private static string Describe(ServerMessage message)
    {
        return message switch
        {
            JoinAck ack => $"JoinAck id={ack.PlayerId}",
            Snapshot snap => $"Snapshot players={snap.Players.Count} enemies={snap.Enemies.Count}",
            ChatServerMessage chat => $"Chat '{chat.Message}'",
            PongMessage pong => $"Pong {pong.ServerTime}",
            ErrorMessage err => $"Error '{err.Message}'",
            _ => "Unknown"
        };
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
}

