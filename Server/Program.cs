using System.Net;
using Server.Client;
using Server.Net;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Any(a => a.Equals("--help", StringComparison.OrdinalIgnoreCase)))
        {
            PrintHelp();
            return 0;
        }

        if (args.Any(a => a.Equals("--client", StringComparison.OrdinalIgnoreCase)))
        {
            return await ClientRunner.RunAsync(args);
        }

        return await GameServer.RunAsync(args);
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Usage:");
        Console.WriteLine("  Server.exe [--host=0.0.0.0] [--port=7777] [--tick=20]");
        Console.WriteLine("  Server.exe --client [--host=127.0.0.1] [--port=7777] [--name=Player] [--once]");
    }
}
