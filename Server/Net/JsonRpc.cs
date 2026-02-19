using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Server.Protocol;

namespace Server.Net;

public static class JsonRpc
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task WriteAsync(NetworkStream stream, ServerMessage message, CancellationToken ct)
    {
        string json = JsonSerializer.Serialize(message, message.GetType(), Options);
        byte[] payload = Encoding.UTF8.GetBytes(json);
        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, payload.Length);
        await stream.WriteAsync(header, 0, header.Length, ct);
        await stream.WriteAsync(payload, 0, payload.Length, ct);
    }

    public static async Task WriteAsync(NetworkStream stream, ClientMessage message, CancellationToken ct)
    {
        string json = JsonSerializer.Serialize(message, message.GetType(), Options);
        byte[] payload = Encoding.UTF8.GetBytes(json);
        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, payload.Length);
        await stream.WriteAsync(header, 0, header.Length, ct);
        await stream.WriteAsync(payload, 0, payload.Length, ct);
    }

    public static async Task<ClientMessage?> ReadClientMessageAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[]? payload = await ReadPayloadAsync(stream, ct);
        if (payload == null)
        {
            return null;
        }

        string json = Encoding.UTF8.GetString(payload);
        using var doc = JsonDocument.Parse(json);
        string? type = doc.RootElement.GetProperty("type").GetString();

        return type switch
        {
            "join" => JsonSerializer.Deserialize<JoinRequest>(json, Options),
            "input" => JsonSerializer.Deserialize<PlayerInput>(json, Options),
            "chat" => JsonSerializer.Deserialize<ChatMessage>(json, Options),
            "ping" => JsonSerializer.Deserialize<PingMessage>(json, Options),
            _ => null
        };
    }

    public static async Task<ServerMessage?> ReadServerMessageAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[]? payload = await ReadPayloadAsync(stream, ct);
        if (payload == null)
        {
            return null;
        }

        string json = Encoding.UTF8.GetString(payload);
        using var doc = JsonDocument.Parse(json);
        string? type = doc.RootElement.GetProperty("type").GetString();

        return type switch
        {
            "joinAck" => JsonSerializer.Deserialize<JoinAck>(json, Options),
            "snapshot" => JsonSerializer.Deserialize<Snapshot>(json, Options),
            "chat" => JsonSerializer.Deserialize<ChatServerMessage>(json, Options),
            "pong" => JsonSerializer.Deserialize<PongMessage>(json, Options),
            "error" => JsonSerializer.Deserialize<ErrorMessage>(json, Options),
            _ => null
        };
    }

    private static async Task<byte[]?> ReadPayloadAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] header = new byte[4];
        if (!await ReadExactAsync(stream, header, ct))
        {
            return null;
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length <= 0 || length > 1024 * 1024)
        {
            return null;
        }

        byte[] payload = new byte[length];
        if (!await ReadExactAsync(stream, payload, ct))
        {
            return null;
        }

        return payload;
    }

    private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer, offset, buffer.Length - offset, ct);
            if (read == 0)
            {
                return false;
            }

            offset += read;
        }

        return true;
    }
}

