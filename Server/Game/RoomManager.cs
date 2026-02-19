using Server.Net;
using Server.Protocol;

namespace Server.Game;

public sealed class RoomManager
{
    private readonly Room _defaultRoom = new("lobby");

    public void HandleMessage(Session session, ClientMessage message)
    {
        _defaultRoom.HandleMessage(session, message);
    }

    public void RemoveSession(Session session)
    {
        _defaultRoom.RemoveSession(session);
    }

    public void UpdateAndBroadcast(ulong tick, float dt)
    {
        _defaultRoom.UpdateAndBroadcast(tick, dt);
    }
}

