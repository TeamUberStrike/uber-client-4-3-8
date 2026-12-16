using UnityEngine;

// "Full House" (Team Deathmatch / Team Elimination / Instakill game option, FpsGameMode.FullHouseFlag).
// Players join a team and spawn as usual, but nobody can move, jump, shoot or use quick items
// until every slot of the room is taken. Mouse look and the Tab screen keep working.
// When the room is full: "Match Starts In 5, 4, 3, 2, 1, Fight" and the match is on.
// Once a match has started it keeps running if someone leaves.
public static class FullHouse
{
    public const float CountdownSeconds = 5f;

    // true while the local player has to stand still (waiting for players or counting down)
    public static bool Holding { get; private set; }

    public static bool IsCountingDown { get { return _goTime > 0; } }

    public static void Reset()
    {
        Holding = false;
        _started = false;
        _goTime = 0;
        _inGrace = false;
    }

    // Only the start matters: once the game is on it never waits again in this room (no matter who
    // leaves, and not for the next match or round either).
    public static void Update(TeamDeathMatchGameMode mode)
    {
        if (mode == null)
        {
            Holding = false;
            return;
        }
        Update(mode, mode.BlueTeamPlayerCount + mode.RedTeamPlayerCount, mode.BlueTeamSplat + mode.RedTeamSplat > 0);
    }

    // Deathmatch (the Instakill rooms): everyone who has joined counts, a kill means the match is on.
    public static void UpdateDeathMatch(DeathMatchGameMode mode)
    {
        if (mode == null)
        {
            Holding = false;
            return;
        }

        bool played = false;
        foreach (UberStrike.Realtime.Common.CharacterInfo player in mode.Players.Values)
        {
            if (player.Kills > 0)
            {
                played = true;
                break;
            }
        }
        Update(mode, mode.Players.Count, played);
    }

    private static void Update(FpsGameMode mode, int joined, bool played)
    {
        if (_started || !FpsGameMode.IsFullHouse(mode.GameData))
        {
            Holding = false;
            return;
        }

        // joined a match that is already being played (somebody left and we took the slot)
        if (!IsCountingDown && played)
        {
            Start();
            return;
        }

        // once the countdown runs it always ends with "Fight" (no restart if somebody leaves
        // or switches team meanwhile)
        if (IsCountingDown)
        {
            if (Time.time >= _goTime)
            {
                Start();
                return;
            }
            if (!mode.IsWaitingForSpawn)
                PlayerStateMsgHud.Instance.DisplayNone();
            Holding = true;
            return;
        }

        int max = mode.GameData.MaxPlayers;

        if (joined >= max)
        {
            // the popup counts "Match Starts In 5..1" and says "Fight" when we let go
            _goTime = Time.time + CountdownSeconds;
            PopupHud.Instance.PopupRoundStart("Match Starts In");
            if (!mode.IsWaitingForSpawn)
                PlayerStateMsgHud.Instance.DisplayNone();
        }
        else if (!mode.IsWaitingForSpawn)
        {
            PlayerStateMsgHud.Instance.DisplayFullHouseWaitingMsg(joined, max);
        }

        Holding = true;
    }

    // Team Elimination: the server runs the rounds. Its grace countdown before a round is the
    // 5..1 "Fight" (shown as "Match Starts In" while we hold), so we hold until the first round
    // starts. The server must not start that round before the room is full (HaZard).
    public static void UpdateElimination(TeamEliminationGameMode mode)
    {
        if (_started || mode == null || !FpsGameMode.IsFullHouse(mode.GameData))
        {
            Holding = false;
            return;
        }

        // joined a match that already has rounds played
        if (mode.BlueTeamSplat + mode.RedTeamSplat > 0)
        {
            Start();
            return;
        }

        int joined = mode.BlueTeamPlayerCount + mode.RedTeamPlayerCount;
        int max = mode.GameData.MaxPlayers;
        if (joined < max && !_inGrace && !mode.IsWaitingForSpawn && !PlayerSpectatorControl.Instance.IsEnabled)
            PlayerStateMsgHud.Instance.DisplayFullHouseWaitingMsg(joined, max);

        Holding = true;
    }

    public static void OnEliminationGrace()
    {
        _inGrace = true;
        if (Holding) PlayerStateMsgHud.Instance.DisplayNone();
    }

    public static void OnEliminationRoundStart()
    {
        _inGrace = false;
        if (!_started) Start();
    }

    // the text of the grace countdown popup
    public static string GracePrefix
    {
        get { return Holding ? "Match Starts In" : "Round Starts In"; }
    }

    private static void Start()
    {
        _started = true;
        _goTime = 0;
        Holding = false;
        PlayerStateMsgHud.Instance.DisplayNone();
    }

    private static bool _started;
    private static bool _inGrace;
    private static float _goTime;
}
