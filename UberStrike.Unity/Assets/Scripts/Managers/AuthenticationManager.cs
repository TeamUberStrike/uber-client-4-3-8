using System;
using System.Collections;
using System.IO;
using System.Text;
using Cmune.DataCenter.Common.Entities;
using Cmune.Util;
using UberStrike.Core.Serialization;
using UberStrike.Core.Types;
using UberStrike.Core.ViewModel;
using UberStrike.Realtime.NakamaAdapter;
using UberStrike.WebService.Unity;
using UnityEngine;
using UnityEngine.Networking;

public class AuthenticationManager : Singleton<AuthenticationManager>
{
#if UNITY_EDITOR
    // Used to streamline WebPlayer testing
    // We load the test account from the PlayerPrefs - if it's invalid, we just show the login panel
    private string testWebPlayerEmail;
    private string testWebPlayerPassword;
#endif

    private bool _forceTutorialStart = false;
    private ProgressPopupDialog _progress;

    private AuthenticationManager()
    {
        _progress = new ProgressPopupDialog(LocalizedStrings.SettingUp, LocalizedStrings.ProcessingLogin);

#if UNITY_EDITOR
        testWebPlayerPassword = CmunePrefs.ReadKey<string>(CmunePrefs.Key.Player_Password);
        testWebPlayerEmail = CmunePrefs.ReadKey<string>(CmunePrefs.Key.Player_Email);
#endif
    }

    public void LoginByChannel()
    {
        switch (ApplicationDataManager.Channel)
        {
            case ChannelType.WebPortal:
            case ChannelType.WebFacebook:
            case ChannelType.Kongregate:
                {
#if UNITY_EDITOR
                    Debug.LogWarning(string.Format("Using test account to simulate {2} WebPlayer login. Email={0} Password={1}", testWebPlayerEmail, testWebPlayerPassword, ApplicationDataManager.Channel.ToString()));
                    AuthenticateMember(testWebPlayerEmail, testWebPlayerPassword);
#else
                    AuthenticateMember(ApplicationDataManager.WebPlayerSrcValues);
#endif
                    break;
                }
            case ChannelType.OSXStandalone:
            case ChannelType.WindowsStandalone:
            case ChannelType.MacAppStore:
            case ChannelType.Android:
            case ChannelType.IPad:
            case ChannelType.IPhone:
                {
                    // Show the login panel
                    MenuPageManager.Instance.LoadPage(PageType.Login, true);
                    break;
                }
            default:
                {
                    CmuneDebug.LogError("No login mode defined for unsupported channel: " + ApplicationDataManager.Channel);
                    break;
                }
        }
    }

    public void AuthenticateMember(string emailAddress, string password)
    {
        MonoRoutine.Start(StartAuthenticateMember(emailAddress, password, null));
    }

    public void AuthenticateMember(WebPlayerSrcValues webArguments)
    {
        MonoRoutine.Start(StartAuthenticateMember(string.Empty, string.Empty, webArguments));
    }

    private IEnumerator StartAuthenticateMember(string emailAddress, string password, WebPlayerSrcValues webArguments)
    {
        // Choose the right authentication method
        _progress.Text = "Authenticating Account";
        _progress.ManualProgress = 0.1f;
        PopupSystem.Show(_progress);
        MemberAuthenticationResultView loginResult = null;

        yield return DeviceCheck.Run("login");
        if (!DeviceLock.IsAllowed)
        {
            PopupSystem.HideMessage(_progress);
            yield break;
        }

        if (webArguments != null && webArguments.IsValid)
        {
            yield return UberStrike.WebService.Unity.AuthenticationWebServiceClient.LoginMemberCookie(
                webArguments.Cmid,
                webArguments.Expiration,
                webArguments.Content,
                webArguments.Hash,
                ApplicationDataManager.Channel,
                DeviceCheck.MachineId(SystemInfo.deviceUniqueIdentifier),
                ApplicationDataManager.VersionShort,
                (ev) => loginResult = ev,
                (ex) =>
                {
                    DebugConsoleManager.SendExceptionReport(ex.Message, ex.StackTrace);
                });
        }
        else if (!string.IsNullOrEmpty(emailAddress) && !string.IsNullOrEmpty(password))
        {
            yield return AuthenticationWebServiceClient.LoginMemberEmail(emailAddress, password, ApplicationDataManager.Channel, DeviceCheck.MachineId(SystemInfo.deviceUniqueIdentifier), ApplicationDataManager.VersionShort,
                (ev) => loginResult = ev,
                (ex) =>
                {
                    DebugConsoleManager.SendExceptionReport(ex.Message, ex.StackTrace);
                });
        }
        else
        {
            ShowLoginErrorPopup(LocalizedStrings.Error, "The email address or password you are trying to use is empty.");
            yield break;
        }

        // Check authorization
        if (loginResult == null)
        {
            //ShowLoginErrorPopup(LocalizedStrings.Error, "Login was unsuccessful. There was an error communicating with the server.");
            ShowLoginErrorPopup(LocalizedStrings.Error, "There was a problem loading UberStrike. Please check your internet connection and try again.");
            yield break;
        }
        else if (loginResult.MemberAuthenticationResult != MemberAuthenticationResult.Ok)
        {
            PopupSystem.HideMessage(_progress);

            if (loginResult.MemberAuthenticationResult == MemberAuthenticationResult.IsBetaRestricted)
            {
                int cmid = loginResult.MemberView != null ? loginResult.MemberView.PublicProfile.Cmid : 0;
                if (cmid <= 0)
                {
                    ShowLoginErrorPopup(LocalizedStrings.Error, LocalizedStrings.UnspecifiedErrorMsg);
                    yield break;
                }

                    ShowBetaAccessPopup(cmid);
                    yield break;
            }

            LoginPanelGUI.ErrorMessage = LocalizedStrings.LoginFailed + ": " + loginResult.MemberAuthenticationResult.ToString();
            LoginPanelGUI.IsBanned = loginResult.MemberAuthenticationResult == MemberAuthenticationResult.IsBanned;
            if (Application.isEditor || Application.platform == RuntimePlatform.WebGLPlayer)
            {
                ApplicationDataManager.Instance.LockApplication(
                    LoginPanelGUI.IsBanned ? LocalizedStrings.YourAccountHasBeenBanned : LoginPanelGUI.ErrorMessage);
            }
            else
            {
                PanelManager.Instance.OpenPanel(PanelType.Login);
            }
            yield break;
        }

        if (!NakamaConfig.Current.DevAuth && string.IsNullOrEmpty(NakamaConfig.Current.Token) && NakamaSession.TokenProvider == null)
        {
            yield return LoadRealtimeToken(emailAddress, password, webArguments);
            if (string.IsNullOrEmpty(NakamaSession.WebToken))
            {
                ShowLoginErrorPopup(LocalizedStrings.Error, "There was a problem loading UberStrike. Please check your internet connection and try again.");
                yield break;
            }
        }

        PlayerDataManager.Instance.ServerLocalPlayerMemberView = loginResult.MemberView;
        ApplicationDataManager.ServerDateTime = loginResult.ServerTime;
        CmuneEventHandler.Route(new LoginEvent(loginResult.MemberView.PublicProfile.AccessLevel));

        _progress.Text = "Loading Friends List";
        _progress.ManualProgress = 0.15f;
        yield return MonoRoutine.Start(CommsManager.Instance.GetContactsByGroups());

        // Get the level caps
        _progress.Text = "Loading Character Data";
        _progress.ManualProgress = 0.2f;

        yield return UserWebServiceClient.GetLevelCapsView(
             ApplicationDataManager.Instance.SetLevelCapsView,
             (ex) =>
             {
                 DebugConsoleManager.SendExceptionReport(ex.Message, ex.StackTrace);
                 ApplicationDataManager.Instance.LockApplication("There was an error loading player level data.");
             });

        //set the player statistics view after we got the level caps
        PlayerDataManager.Instance.SetPlayerStatisticsView(loginResult.PlayerStatisticsView);

        // Get the live feeds (only if we are not on MAS or OSX Standalones, as the top area of the menu is blocked by OS X - it's a Unity bug... grrr)
        if (ApplicationDataManager.Channel != ChannelType.MacAppStore && ApplicationDataManager.Channel != ChannelType.OSXStandalone)
        {
            _progress.Text = "Loading News Feeds";
            _progress.ManualProgress = 0.3f;

            yield return ApplicationWebServiceClient.GetLiveFeed(
                 GlobalUIRibbon.Instance.SetLiveFeeds,
                 (ex) =>
                 {
                     DebugConsoleManager.SendExceptionReport(ex.Message, ex.StackTrace);
                     ApplicationDataManager.Instance.LockApplication("There was an error getting the latest news.");
                 });
        }

        // Get all maps dynamically
        _progress.Text = "Loading Map Data";
        _progress.ManualProgress = 0.4f;

        bool mapsLoadedSuccessfully = true;
        MapType mapType = MapType.StandardDefinition;
        switch (ApplicationDataManager.Channel)
        {
            case ChannelType.MacAppStore:
            case ChannelType.WindowsStandalone:
            case ChannelType.Android:
            case ChannelType.IPhone:
            case ChannelType.IPad:
                // Mobile ships HD map assets too (per the mobile-il2cpp build); request HD
                // map data so the definitions match the baked scenes (server 4.3.8 rows are HD).
                mapType = MapType.HighDefinition;
                break;
        }
        yield return ApplicationWebServiceClient.GetMaps(ApplicationDataManager.VersionShort, UberStrike.Core.Types.LocaleType.en_US, mapType,
            (callback) =>
            {
                mapsLoadedSuccessfully = LevelManager.Instance.InitializeMapsToLoad(callback);
            },
            (ex) =>
            {
                DebugConsoleManager.SendExceptionReport(ex.Message, ex.StackTrace);
                ApplicationDataManager.Instance.LockApplication("There was an error loading the maps.");
            });

        if (!mapsLoadedSuccessfully)
        {
            ShowLoginErrorPopup(LocalizedStrings.Error, "There was an error getting the Maps.\nPlease contact support@cmune.com");
            PopupSystem.HideMessage(_progress);
            yield break;
        }

        // Get the Item Mall
        _progress.ManualProgress = 0.5f;
        _progress.Text = "Loading Weapons and Gear";

        yield return MonoRoutine.Start(ItemManager.Instance.StartGetShop());

        // If the Item Mall failed
        if (!ItemManager.Instance.ValidateItemMall())
        {
            ShowLoginErrorPopup("Error Getting Shop Data", "There was an error getting the Shop Data.\nPlease contact support@cmune.com");
            PopupSystem.HideMessage(_progress);
            yield break;
        }

        // Get the players inventory
        _progress.ManualProgress = 0.6f;
        _progress.Text = "Loading Player Inventory";

        yield return MonoRoutine.Start(ItemManager.Instance.StartGetInventory(false));

        if (!InventoryManager.Instance.HasPrivateersLicense())
        {
            ShowLoginErrorPopup(LocalizedStrings.Error, "It looks like you're trying to login with an old account.\nPlease contact support@cmune.com to upgrade.");
            yield break;
        }

        // Get the players loadout
        _progress.ManualProgress = 0.7f;
        _progress.Text = "Getting Player Loadout";

        yield return MonoRoutine.Start(PlayerDataManager.Instance.StartGetLoadout());
        // If the loadout failed
        if (!LoadoutManager.Instance.ValidateLoadout())
        {
            ShowLoginErrorPopup("Error Getting Player Loadout", "There was an error getting the Player Loadout.\nPlease contact support@cmune.com");
            yield break;
        }

        // Get the players statistics
        _progress.ManualProgress = 0.85f;
        _progress.Text = "Loading Player Statistics";
        yield return MonoRoutine.Start(PlayerDataManager.Instance.StartGetMember());

        // If players statistics failed
        if (!PlayerDataManager.Instance.ValidateMemberData())
        {
            ShowLoginErrorPopup("Error Getting Player Statistics", "There was an error getting the Player Statistics.\nPlease contact support@cmune.com");
            yield break;
        }

        // Checking in clan
        _progress.ManualProgress = 0.9f;
        _progress.Text = "Loading Clan Data";

        yield return ClanWebServiceClient.GetMyClanId(PlayerDataManager.CmidSecure, CommonConfig.ApplicationIdUberstrike,
            (id) =>
            {
                PlayerDataManager.ClanID = id;
                ClanDataManager.Instance.RefreshClanData(true);
            },
            (ex) =>
            {
                DebugConsoleManager.SendExceptionReport(ex.Message, ex.StackTrace);
            });

        // Show the menu bar in the browser
        ApplicationDataManager.Instance.ShowMenuTabsInBrowser();

        // Save the last login credentials
        CmunePrefs.WriteKey(CmunePrefs.Key.Player_Email, emailAddress);
        CmunePrefs.WriteKey(CmunePrefs.Key.Player_Password, password);

        // Update the email address stored in PlayerDataManager (mostly useful for standalone/mobile builds where we pass the email in some Urls)
        if (!string.IsNullOrEmpty(emailAddress)) PlayerDataManager.EmailSecure = emailAddress;

        GameState.LocalDecorator = AvatarBuilder.Instance.CreateLocalAvatar();

        // If everything went ok, we can load the home scene and show the main menu.
        PopupSystem.HideMessage(_progress);

        yield return new WaitForEndOfFrame();

        LotteryManager.Instance.RefreshLotteryItems();
        yield return new WaitForEndOfFrame();
        InboxManager.Instance.Initialize();
        yield return new WaitForEndOfFrame();
        MasBundleManager.Instance.Initialize();
        yield return new WaitForEndOfFrame();

        if (loginResult.WeeklySpecial != null)
        {
            ItemPromotionManager.Instance.WeeklySpecial = new ItemPromotionView(loginResult.WeeklySpecial);
        }

        // temporarily remove the tutorial since we are mobile only and the tutorial needs to be redone for mobile, eg dont show WASD tooltip but mobile UI
        //if (!loginResult.IsTutorialComplete || _forceTutorialStart)
        //{
        //    GameStateController.Instance.LoadLevel(0);
        //    GameStateController.Instance.LoadGameMode(GameMode.Tutorial);
        //}
        //else if (!loginResult.IsAccountComplete)
        if (!loginResult.IsAccountComplete)
        {
            // Get the player to choose an in-game name
            PanelManager.Instance.OpenPanel(PanelType.CompleteAccount);
        }
        else
        {
            // Authentication completed successfully, allow the player to access the home screen
            MenuPageManager.Instance.LoadPage(PageType.Home);
            GlobalUIRibbon.IsVisible = true;
            GlobalUIRibbon.Instance.Show();

            //lucky draw is only available 1x per day
            if (loginResult.LuckyDraw != null)
            {
                var popup = LotteryManager.Instance.RunLuckyDraw(loginResult.LuckyDraw.ToUnityItem());
                popup.ShowNavigationArrows = false;
                popup.HelpText = "CLAIM YOUR DAILY LUCK";

                //show facebook popup right after (1x day)
                if (ApplicationDataManager.Channel == ChannelType.WebFacebook)
                {
                    EventPopupManager.Instance.AddEventPopup(new FacebookInvitePopupDialog());
                }
            }
        }
    }

    [Serializable]
    private class RealtimeTokenReply
    {
        public string token;
    }

    // The realtime server does not believe the client who it is: the web service checks the login again and signs a token.
    private static IEnumerator LoadRealtimeToken(string email, string password, WebPlayerSrcValues web)
    {
        NakamaSession.WebToken = null;
        bool cookie = web != null && web.IsValid;
        using (var s = new MemoryStream())
        {
            Int32Proxy.Serialize(s, cookie ? web.Cmid : 0);
            DateTimeProxy.Serialize(s, cookie ? web.Expiration : DateTime.MinValue);
            StringProxy.Serialize(s, cookie ? web.Content : string.Empty);
            StringProxy.Serialize(s, cookie ? web.Hash : string.Empty);
            StringProxy.Serialize(s, cookie ? string.Empty : email);
            StringProxy.Serialize(s, cookie ? string.Empty : password);
            StringProxy.Serialize(s, DeviceCheck.Token);
            _realtimeTokenRequest = Encoding.ASCII.GetBytes(Convert.ToBase64String(Cryptography.RijndaelEncrypt(s.ToArray(), Configuration.EncryptionPassPhrase, Configuration.EncryptionInitVector)));
        }
        yield return RequestRealtimeToken();
    }

    // The token also holds the name: the other players see a new one after a new login on the realtime server.
    public static IEnumerator OnNameChanged()
    {
        if (!NakamaConfig.Current.DevAuth)
            yield return RequestRealtimeToken();
        if (!GameState.HasCurrentGame)
            NakamaSession.Instance.LoginAgain();
    }

    private static byte[] _realtimeTokenRequest;

    private static IEnumerator RequestRealtimeToken()
    {
        using (var request = new UnityWebRequest(Configuration.WebserviceBaseUrl + "RealtimeToken.ashx", "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(_realtimeTokenRequest);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "text/plain");
            request.timeout = 10;
            yield return request.SendWebRequest();
            RealtimeTokenReply reply = null;
            try
            {
                if (request.result == UnityWebRequest.Result.Success)
                    reply = JsonUtility.FromJson<RealtimeTokenReply>(request.downloadHandler.text);
            }
            catch (ArgumentException)
            {
            }
            if (reply != null && !string.IsNullOrEmpty(reply.token))
                NakamaSession.WebToken = reply.token;
            else
                Debug.LogWarning("[nakama] no login token from the web service: " + request.responseCode + " " + request.error);
        }
    }

    private void ShowLoginErrorPopup(string title, string message)
    {
        PopupSystem.HideMessage(_progress);
        PopupSystem.ShowMessage(title, message, PopupSystem.AlertType.OK,
            () =>
            {
                LoginPanelGUI.ErrorMessage = string.Empty;
                LoginByChannel();
            });
    }

    private const string StripeBuyAccessUrl = "https://buy.stripe.com/bJe4gsbUf64010La1nao800";

    private void ShowBetaAccessPopup(int cmid)
    {
        string buyAccessUrl = BuildStripeBuyAccessUrl(cmid);

        BasePopupDialog popup = PopupSystem.ShowMessage(
            "Welcome to UberStrike 4.3",
            "Unlock your account with a one-time purchase and start playing.\n\nTap BUY NOW below, or visit uberstrike.com/access",
            PopupSystem.AlertType.OK,
            "BUY NOW",
            () =>
            {
                ApplicationDataManager.OpenUrl("Complete your purchase on the payment page", buyAccessUrl);
                PanelManager.Instance.OpenPanel(PanelType.Login);
            }) as BasePopupDialog;

        if (popup != null)
        {
            popup.MobileScaleExtra = 1.5f;
        }
    }

    private static string BuildStripeBuyAccessUrl(int cmid)
    {
        string buyAccessUrl = StripeBuyAccessUrl;

        if (cmid > 0)
        {
            string separator = buyAccessUrl.Contains("?") ? "&" : "?";

            buyAccessUrl += separator + "client_reference_id=" + Uri.EscapeDataString(cmid.ToString());
        }

        return buyAccessUrl;
    }
}
