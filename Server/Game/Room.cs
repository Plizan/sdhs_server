using System.Numerics;
using Server.Net;
using Server.Protocol;

namespace Server.Game;

public sealed class Room
{
    private readonly Dictionary<long, RoomPlayer> _players = new();
    private readonly object _lock = new();
    private EnemyState _enemy = new(1, new Vec2(0, 0));
    private float _enemyPhase;
    private const float PlayerSpeed = 4.0f;

    public Room(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public void HandleMessage(Session session, ClientMessage message)
    {
        lock (_lock)
        {
            switch (message)
            {
                case JoinRequest join:
                    HandleJoin(session, join);
                    break;
                case PlayerInput input:
                    HandleInput(session, input);
                    break;
                case ChatMessage chat:
                    Broadcast(new ChatServerMessage(chat.Message));
                    break;
                case PingMessage ping:
                    session.SendAsync(new PongMessage(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                    break;
            }
        }
    }

    public void RemoveSession(Session session)
    {
        lock (_lock)
        {
            if (_players.Remove(session.Id, out RoomPlayer? player))
            {
                Console.WriteLine($"[LEAVE] {player.Name} left room '{Name}' ({_players.Count} players remain)");
                Broadcast(new ChatServerMessage($"{player.Name} left."));
            }
        }
    }

    public void UpdateAndBroadcast(ulong tick, float dt)
    {
        var snapshot = new List<PlayerState>();
        lock (_lock)
        {
            foreach (RoomPlayer player in _players.Values)
            {
                player.Position += player.Input * PlayerSpeed * dt;
                snapshot.Add(new PlayerState(
                    (ulong)player.Id,
                    player.Name,
                    new Vec2(player.Position.X, player.Position.Y)
                ));
            }

            _enemyPhase += dt;
            Vector2 enemyPos = new(MathF.Cos(_enemyPhase) * 6f, MathF.Sin(_enemyPhase) * 6f);
            _enemy = _enemy with { Pos = new Vec2(enemyPos.X, enemyPos.Y) };

            var enemies = new List<EnemyState> { _enemy };
            Broadcast(new Snapshot(snapshot, enemies, tick));
        }
    }

    private void HandleJoin(Session session, JoinRequest request)
    {
        string name = string.IsNullOrWhiteSpace(request.Name) ? $"Player{session.Id}" : request.Name.Trim();
        if (!_players.TryGetValue(session.Id, out RoomPlayer? player))
        {
            player = new RoomPlayer(session.Id, session) { Name = name };
            _players[session.Id] = player;
            Console.WriteLine($"[JOIN] {player.Name} (Client#{player.Id}) joined room '{Name}' ({_players.Count} players)");
            Broadcast(new ChatServerMessage($"{player.Name} joined."));
        }
        else
        {
            player.Name = name;
        }

        session.SendAsync(new JoinAck((ulong)player.Id));
    }

    private void HandleInput(Session session, PlayerInput input)
    {
        if (_players.TryGetValue(session.Id, out RoomPlayer? player))
        {
            player.Input = new Vector2(input.Dx, input.Dy);
        }
    }

    private void Broadcast(ServerMessage message)
    {
        foreach (RoomPlayer player in _players.Values)
        {
            player.Session.SendAsync(message);
        }
    }

    private sealed class RoomPlayer
    {
        public RoomPlayer(long id, Session session)
        {
            Id = id;
            Session = session;
        }

        public long Id { get; }
        public string Name { get; set; } = string.Empty;
        public Session Session { get; }
        public Vector2 Position { get; set; }
        public Vector2 Input { get; set; }
    }
}

