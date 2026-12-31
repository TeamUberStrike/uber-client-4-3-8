using System.Collections.Generic;
using Cmune.Realtime.Common;
using Cmune.Realtime.Photon.Client;
using Cmune.Util;
using UberStrike.Realtime.Common;
using UberStrike.Realtime.NakamaAdapter;

public static class GameListManager
{
    private static Dictionary<CmuneRoomID, GameMetaData> _gameList = new Dictionary<CmuneRoomID, GameMetaData>();
    private static bool _hasProtectedGames;

    public static int PlayersCount { get; private set; }

    public static IEnumerable<GameMetaData> GameList { get { return GameListManager._gameList.Values; } }

    public static int GamesCount { get { return GameListManager._gameList.Count; } }

    static GameListManager()
    {
        CmuneEventHandler.AddListener<RoomListUpdatedEvent>(OnGameListUpdated);
    }

    /// <summary>
    /// Call this Initialization once, to listen properly to RoomListUpdatedEvent & ServerLoadQueryEvent
    /// </summary>
    public static void Init()
    {
        //only important to run the static constructor and listen to the game list update events
    }

    private static void OnGameListUpdated(RoomListUpdatedEvent ev)
    {
        PlayersCount = 0;
        _gameList.Clear();
        _hasProtectedGames = false;

        foreach (RoomMetaData room in ev.Rooms)
        {
            if (room.RoomID.IsVersionCompatible)
            {
                GameMetaData game = room as GameMetaData;
                if (game != null)
                {
                    if (GameLoader.IsProtected(game))
                    {
                        _hasProtectedGames = true;
                        if (!EasyAntiCheat.Protected)
                            continue; // the server would remove us
                    }

                    PlayersCount += game.ConnectedPlayers;
                    game.Latency = GameServerManager.Instance.GetServerLatency(game.ServerConnection);

                    _gameList[game.RoomID] = game;
                }
            }
        }

        if (ev.IsInitialList && PlayPageGUI.Exists && MenuPageManager.IsCurrentPage(PageType.Play))
        {
            PlayPageGUI.Instance.RefreshGameList();
        }
    }

    public static void UpdateServerLatency(string serverConnection)
    {
        //update game list
        foreach (GameMetaData room in _gameList.Values)
        {
            if (room.ServerConnection == serverConnection || GameServerManager.Instance.PhotonServerCount == 1)
                room.Latency = GameServerManager.Instance.GetServerLatency(room.ServerConnection);
        }
    }

    /// <summary>
    /// For players with Easy Anti-Cheat: this game is also open to players without it (web and mobile).
    /// </summary>
    public static bool IsWithoutAntiCheat(GameMetaData game)
    {
        return _hasProtectedGames && EasyAntiCheat.Protected && !GameLoader.IsProtected(game);
    }

    public static void ClearGameList()
    {
        GameListManager._gameList.Clear();
    }

    public static bool TryGetGame(CmuneRoomID id, out GameMetaData game)
    {
        return _gameList.TryGetValue(id, out game);
    }
}