using UnityEngine;

class InGamePregameLoadoutState : IState
{
    // Players who stay on the join screen without joining get disconnected (not in Training).
    // The last IdleWarning seconds show a red countdown on the join screen (PregameFloatingGUI).
    private const float IdleKickTime = 30;
    private const float IdleWarning = 10;

    private static float _enterTime = -1;

    /// <summary>
    /// Seconds left until the idle disconnect while the countdown shows, otherwise -1.
    /// </summary>
    public static int IdleKickSecondsLeft
    {
        get
        {
            if (_enterTime < 0) return -1;
            float left = _enterTime + IdleKickTime - Time.time;
            return left <= IdleWarning ? Mathf.Max(0, Mathf.CeilToInt(left)) : -1;
        }
    }

    public void OnEnter()
    {
        GamePageManager.Instance.LoadPage(PageType.PreGame);
        HudDrawFlagGroup.Instance.BaseDrawFlag = HudDrawFlags.XpPoints | HudDrawFlags.InGameChat;
        XpPtsHud.Instance.ResetXp(PlayerDataManager.PlayerLevel);
        XpPtsHud.Instance.IsXpPtsTextVisible = false;
        XpPtsHud.Instance.DisplayPermanently();

        _enterTime = GameState.CurrentGameMode == GameMode.Training ? -1 : Time.time;
    }

    public void OnExit()
    {
        _enterTime = -1;
        GamePageManager.Instance.UnloadCurrentPage();
    }

    public void OnUpdate()
    {
        if (_enterTime >= 0 && Time.time >= _enterTime + IdleKickTime)
        {
            _enterTime = -1;
            GameStateController.Instance.UnloadLevelAndLoadPage(PageType.Home);
            PopupSystem.ShowMessage("Disconnected", "You did not join the game within " + (int)IdleKickTime + " seconds.");
        }
    }

    public void OnGUI() { }
}
