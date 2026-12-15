
using System.Collections.Generic;
using Cmune.Realtime.Common;

public class GameServerNameComparer : IComparer<GameServerView>
{
    public int Compare(GameServerView a, GameServerView b)
    {
        return StaticCompare(a, b);
    }

    public static int StaticCompare(GameServerView a, GameServerView b)
    {
        return string.Compare(b.Name, a.Name);
    }
}

public class GameServerLatencyComparer : IComparer<GameServerView>
{
    public int Compare(GameServerView a, GameServerView b)
    {
        return StaticCompare(a, b);
    }

    public static int StaticCompare(GameServerView a, GameServerView b)
    {
        int pingA = a.Data.State == ServerLoadData.Status.Alive ? a.Latency : 1000;
        int pingB = b.Data.State == ServerLoadData.Status.Alive ? b.Latency : 1000;
        int result = pingA.CompareTo(pingB);

        return result == 0 ? GameServerNameComparer.StaticCompare(a, b) : result;
    }
}

public class GameServerPlayerCountComparer : IComparer<GameServerView>
{
    public int Compare(GameServerView a, GameServerView b)
    {
        return StaticCompare(a, b);
    }

    public static int StaticCompare(GameServerView a, GameServerView b)
    {
        int playersA = a.Data.State == ServerLoadData.Status.Alive ? a.Data.PlayersConnected : 1000;
        int playersB = b.Data.State == ServerLoadData.Status.Alive ? b.Data.PlayersConnected : 1000;
        int result = playersA.CompareTo(playersB);

        return result == 0 ? GameServerNameComparer.StaticCompare(a, b) : result;
    }
}
