using Cmune.Realtime.Common;
using UberStrike.Realtime.Common;

public static class GameModes
{
    public const string InstakillName = "Instakill";

    // The mode a room plays: "Instakill" for a Deathmatch or Team Deathmatch room with the Instakill flag.
    public static string GetModeName(GameMetaData game)
    {
        if (game == null) return LocalizedStrings.None;
        return FpsGameMode.IsInstakill(game) ? InstakillName : GetModeName(game.GameMode);
    }

    // The mode of the current game.
    public static string GetCurrentModeName()
    {
        return GameState.HasCurrentGame ? GetModeName(GameState.CurrentGame.GameData) : GetModeName(GameState.CurrentGameMode);
    }

    public static string GetModeName(int gameMode)
    {
        return GameModes.GetModeName((GameMode)gameMode);
    }

    public static string GetModeName(GameMode gameMode)
    {
        switch (gameMode)
        {
            case GameMode.DeathMatch: return LocalizedStrings.DeathMatch;
            case GameMode.TeamDeathMatch: return LocalizedStrings.TeamDeathMatch;
            case GameMode.TeamElimination: return LocalizedStrings.TeamElimination;
            case GameMode.Training: return LocalizedStrings.TrainingCaps;
            default: return LocalizedStrings.None;
        }
    }
}