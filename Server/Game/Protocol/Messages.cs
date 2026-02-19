using System.Text.Json.Serialization;

namespace Server.Protocol;

// Messages sent by client
public abstract record ClientMessage
{
    [JsonPropertyName("type")] public abstract string Type { get; }
}

public record JoinRequest(string Name) : ClientMessage
{
    [JsonPropertyName("type")] public override string Type => "join";
}

public record PlayerInput(float Dx, float Dy) : ClientMessage
{
    [JsonPropertyName("type")] public override string Type => "input";
}

public record ChatMessage(string Message) : ClientMessage
{
    [JsonPropertyName("type")] public override string Type => "chat";
}

public record PingMessage(long ClientTime) : ClientMessage
{
    [JsonPropertyName("type")] public override string Type => "ping";
}

// Messages sent by server
public abstract record ServerMessage
{
    [JsonPropertyName("type")] public abstract string Type { get; }
}

public record JoinAck(ulong PlayerId) : ServerMessage
{
    [JsonPropertyName("type")] public override string Type => "joinAck";
}

public record Snapshot(List<PlayerState> Players, List<EnemyState> Enemies, ulong ServerTick) : ServerMessage
{
    [JsonPropertyName("type")] public override string Type => "snapshot";
}

public record ChatServerMessage(string Message) : ServerMessage
{
    [JsonPropertyName("type")] public override string Type => "chat";
}

public record PongMessage(long ServerTime) : ServerMessage
{
    [JsonPropertyName("type")] public override string Type => "pong";
}

public record ErrorMessage(string Message) : ServerMessage
{
    [JsonPropertyName("type")] public override string Type => "error";
}

// Data structures
public record Vec2(float X, float Y);

public record PlayerState(ulong Id, string Name, Vec2 Pos);

public record EnemyState(uint Id, Vec2 Pos);

