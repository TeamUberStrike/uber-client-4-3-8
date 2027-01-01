// The EOS SDK and Easy Anti-Cheat only exist for the 64bit Windows player. Other builds tell the server their platform.
#if UNITY_STANDALONE_WIN && UNITY_64 && !UNITY_EDITOR
using System;
using System.IO;
using Epic.OnlineServices;
using Epic.OnlineServices.AntiCheatClient;
using Epic.OnlineServices.Connect;
using Epic.OnlineServices.Platform;
using UnityEngine;

namespace UberStrike.Realtime.NakamaAdapter
{
    // Epic Online Services: platform, login and the Easy Anti-Cheat session of the current game room.
    // Wire (match op 90): server hello [0] -> client [0][id token] -> both ways [1][EAC data].
    public sealed class EasyAntiCheat : MonoBehaviour
    {
        const byte KindHello = 0;
        const byte KindData = 1;
        const byte KindReport = 3;
        const float LoginRetrySeconds = 10f;

        [Serializable]
        class Config
        {
            public string productId;
            public string sandboxId;
            public string deploymentId;
            public string clientId;
            public string clientSecret;
        }

        PlatformInterface _platform;
        AntiCheatClientInterface _antiCheat;
        ProductUserId _user;
        bool _loggingIn;
        int _login; // changes with every login and room: an answer to an older login is ignored
        bool _loginExpiring;
        string _cheat; // not reported yet
        int _cheatCmid; // who played when it was found, 0 = nobody was logged in
        string _damage; // EAC reports a damaged game file only once, so every room gets it until the game starts again
        System.Diagnostics.Process _watcher;
        int _watchedCmid;
        static EasyAntiCheat _instance;

        // EAC watches this game: it may play in games that are only for players with EAC
        public static bool Protected { get; private set; }

        // This build has EAC, but the game runs without it and does not start again through the launcher: it says so and ends.
        // A build without eos-config.json has no EAC and runs as before.
        public static bool NotRunning { get; private set; }

        float _nextLogin;

        NakamaPeer _peer;
        string _match;
        bool _helloPending;
        bool _session;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            var go = new GameObject("[Easy Anti-Cheat]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<EasyAntiCheat>();
        }

        void Awake()
        {
            // until EAC runs: the server learns that this Windows game is not protected
            NakamaPeer.AntiCheat = (peer, match, data) => peer.TellServerNoAntiCheat(match, data, "windows");
            string path = Path.Combine(Application.streamingAssetsPath, "eos-config.json");
            if (!File.Exists(path))
            {
                Debug.LogWarning("[eac] off: eos-config.json is missing, see README.md");
                return;
            }

            var init = new InitializeOptions { ProductName = "UberStrike", ProductVersion = Application.version };
            Result r = PlatformInterface.Initialize(ref init);
            if (r != Result.Success && r != Result.AlreadyConfigured)
            {
                Debug.LogError("[eac] EOS failed to initialize: " + r);
                NotRunning = true;
                return;
            }

            Config c = JsonUtility.FromJson<Config>(File.ReadAllText(path));
            var options = new WindowsOptions
            {
                ProductId = c.productId,
                SandboxId = c.sandboxId,
                DeploymentId = c.deploymentId,
                ClientCredentials = new ClientCredentials { ClientId = c.clientId, ClientSecret = c.clientSecret },
                Flags = PlatformFlags.DisableOverlay,
            };
            _platform = PlatformInterface.Create(ref options);
            if (_platform == null)
            {
                Debug.LogError("[eac] EOS platform could not be created, check eos-config.json");
                NotRunning = true;
                return;
            }

            _antiCheat = _platform.GetAntiCheatClientInterface();
            if (_antiCheat == null)
            {
                Debug.LogWarning("[eac] not protected: start the game with start_protected_game.exe");
                NakamaPeer.AntiCheat = OnServerData; // knows the room, so ReportCheat works too
                NotRunning = !RestartProtected();
                return;
            }

            var toServer = new AddNotifyMessageToServerOptions();
            _antiCheat.AddNotifyMessageToServer(ref toServer, null, OnMessageToServer);
            var violated = new AddNotifyClientIntegrityViolatedOptions();
            _antiCheat.AddNotifyClientIntegrityViolated(ref violated, null, OnViolation);
            NakamaPeer.AntiCheat = OnServerData;
            var expiring = new AddNotifyAuthExpirationOptions();
            _platform.GetConnectInterface().AddNotifyAuthExpiration(ref expiring, null, (ref AuthExpirationCallbackInfo d) => _loginExpiring = true);
            Protected = true;
            Debug.Log("[eac] client is protected");
            StartWatcher();
        }

        // EAC closes the game without a word when it finds a cheat tool. UberStrikeWatch.exe sees the exit code and
        // reports it to the server, now or at the next start. It gets "<report url> <token>" lines on stdin.
        void StartWatcher()
        {
            string watcher = Path.Combine(Path.GetDirectoryName(Application.dataPath), "UberStrikeWatch.exe");
            if (!File.Exists(watcher))
                return;
            try
            {
                string id = System.Diagnostics.Process.GetCurrentProcess().Id.ToString();
                _watcher = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(watcher, id)
                    { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[eac] watcher did not start: " + e.Message);
            }
        }

        void Watch(string reportToken)
        {
            if (_watcher == null || reportToken == null || NakamaConfig.Current == null)
                return;
            try
            {
                _watcher.StandardInput.WriteLine(NakamaConfig.Current.Endpoint + "/uber/eac/report " + reportToken);
                _watcher.StandardInput.Flush();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[eac] watcher is gone: " + e.Message);
                _watcher = null;
            }
        }

        // our own checks (CheatDetection): the server kicks and saves it
        public static void ReportCheat(string text)
        {
            Debug.LogError("[eac] cheat found by the game: " + text);
            if (_instance != null)
                _instance.Found(text);
        }

        // UberStrike.exe was started directly: start again through the EAC launcher, once. False = this game stays without EAC.
        static bool RestartProtected()
        {
            const string restarted = "-eacrestarted";
            string folder = Path.GetDirectoryName(Application.dataPath);
            string launcher = Path.Combine(folder, "start_protected_game.exe");
            string[] args = Environment.GetCommandLineArgs();
            if (!File.Exists(launcher) || Array.IndexOf(args, restarted) >= 0)
                return false;
            try
            {
                // keep the other arguments (-nakama ...): the launcher passes them on to the game
                string line = restarted;
                for (int i = 1; i < args.Length; i++)
                    line += " \"" + args[i].Replace("\"", "\\\"") + "\"";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(launcher, line) { WorkingDirectory = folder, UseShellExecute = false });
                Debug.Log("[eac] restarting through start_protected_game.exe");
                Application.Quit();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[eac] launcher did not start: " + e.Message);
                return false;
            }
        }

        void Update()
        {
            if (_platform == null)
                return;

            _platform.Tick();
            if (_match != null && !_peer.InGameRoom(_match))
                Leave();
            if (_antiCheat == null)
                return;

            // from now on the watcher knows who plays, also in the menu
            NakamaLink link = NakamaSession.Instance;
            if (_watcher != null && link.IsReady && link.AuthenticatedCmid != _watchedCmid)
            {
                _watchedCmid = link.AuthenticatedCmid;
                link.Rpc(NakamaFraming.RpcAntiCheatToken, "{}", (reply, error) => Watch(reply == null ? null : NakamaFraming.ParseAntiCheatToken(reply, "report")));
            }

            if (_match != null && (_user == null || _loginExpiring) && !_loggingIn && Time.realtimeSinceStartup > _nextLogin)
            {
                _loginExpiring = false;
                Login();
            }
            if (_helloPending && _user != null && !_loggingIn)
                AnswerHello();
        }

        void OnApplicationQuit()
        {
            NakamaPeer.AntiCheat = null;
            if (_platform == null)
                return;
            Leave();
            _platform.Release();
            _platform = null;
            PlatformInterface.Shutdown();
        }

        // Login with the UberStrike account (server RPC uber_eac_token): no Epic account needed.
        // EAC does not accept anonymous device logins.

        void Login()
        {
            int login = ++_login;
            _loggingIn = true;
            _peer.RequestAntiCheatToken((token, report, error) =>
            {
                Watch(report);
                if (token == null)
                {
                    LoginDone(login, "no token: " + error, null);
                    return;
                }
                if (login != _login)
                    return;
                var o = new LoginOptions { Credentials = new Credentials { Type = ExternalCredentialType.OpenidAccessToken, Token = token } };
                _platform.GetConnectInterface().Login(ref o, null, (ref LoginCallbackInfo d) =>
                {
                    if (d.ResultCode == Result.OperationWillRetry)
                        return;
                    if (d.ResultCode != Result.InvalidUser || d.ContinuanceToken == null)
                    {
                        LoginDone(login, d.ResultCode.ToString(), d.ResultCode == Result.Success ? d.LocalUserId : null);
                        return;
                    }
                    var create = new CreateUserOptions { ContinuanceToken = d.ContinuanceToken };
                    _platform.GetConnectInterface().CreateUser(ref create, null, (ref CreateUserCallbackInfo u) =>
                    {
                        if (u.ResultCode != Result.OperationWillRetry)
                            LoginDone(login, u.ResultCode.ToString(), u.ResultCode == Result.Success ? u.LocalUserId : null);
                    });
                });
            });
        }

        void LoginDone(int login, string result, ProductUserId user)
        {
            if (login != _login)
                return;
            _loggingIn = false;
            _nextLogin = Time.realtimeSinceStartup + LoginRetrySeconds;
            _user = user;
            if (user != null)
                Debug.Log("[eac] signed in to EOS");
            else
                Debug.LogWarning("[eac] EOS login failed: " + result);
        }

        // game room

        void OnServerData(NakamaPeer peer, string match, byte[] data)
        {
            if (data.Length == 1 && data[0] == KindHello)
            {
                Leave();
                _peer = peer;
                _match = match;
                _helloPending = true;
                // sign in for every room: the player can change the account in between
                _user = null;
                _nextLogin = 0f;
                Report();
                if (_antiCheat == null)
                    peer.TellServerNoAntiCheat(match, data, "windows");
            }
            else if (data.Length > 1 && data[0] == KindData && _session && match == _match)
            {
                var o = new ReceiveMessageFromServerOptions { Data = new ArraySegment<byte>(data, 1, data.Length - 1) };
                Result r = _antiCheat.ReceiveMessageFromServer(ref o);
                if (r != Result.Success)
                    Debug.LogWarning("[eac] message from server: " + r);
            }
        }

        void AnswerHello()
        {
            _helloPending = false;
            var copy = new CopyIdTokenOptions { LocalUserId = _user };
            IdToken? token;
            Result r = _platform.GetConnectInterface().CopyIdToken(ref copy, out token);
            if (r != Result.Success || token == null)
            {
                // login expired: sign in again, then answer
                Debug.LogWarning("[eac] id token: " + r);
                _user = null;
                _helloPending = true;
                return;
            }

            var begin = new BeginSessionOptions { LocalUserId = _user, Mode = AntiCheatClientMode.ClientServer };
            r = _antiCheat.BeginSession(ref begin);
            if (r != Result.Success)
            {
                Debug.LogError("[eac] session did not start: " + r);
                return;
            }
            _session = true;
            Send(KindHello, new ArraySegment<byte>(System.Text.Encoding.ASCII.GetBytes((string)token.Value.JsonWebToken)));
            Debug.Log("[eac] session started");
        }

        void Leave()
        {
            _helloPending = false;
            _match = null;
            _peer = null;
            _login++;
            _loggingIn = false; // the token for a login never arrives when the player has left
            if (!_session)
                return;
            _session = false;
            var end = new EndSessionOptions();
            Debug.Log("[eac] session ended: " + _antiCheat.EndSession(ref end));
        }

        void OnMessageToServer(ref OnMessageToServerCallbackInfo d)
        {
            Send(KindData, d.MessageData);
        }

        bool Send(byte kind, ArraySegment<byte> body)
        {
            if (_peer == null)
                return false;
            var data = new byte[body.Count + 1];
            data[0] = kind;
            Buffer.BlockCopy(body.Array, body.Offset, data, 1, body.Count);
            bool sent = _peer.SendAntiCheat(_match, data);
            if (!sent)
                Debug.LogWarning("[eac] message to server not sent");
            return sent;
        }

        // The server kicks and saves it, and bans for a cheat. Found in the menu: sent when the next room says hello.
        // A cheat is reported once and only for the player who had it, or a second player of this PC would be banned too.
        void Report()
        {
            if (_match == null)
                return;
            if (_cheatCmid != 0 && _cheatCmid != NakamaSession.Instance.AuthenticatedCmid)
                _cheat = null;
            string text = _cheat ?? _damage;
            if (text != null && Send(KindReport, new ArraySegment<byte>(System.Text.Encoding.UTF8.GetBytes(text))))
                _cheat = null;
        }

        void Found(string cheat)
        {
            _cheat = cheat;
            _cheatCmid = NakamaSession.Instance.AuthenticatedCmid;
            Report();
        }

        void OnViolation(ref OnClientIntegrityViolatedCallbackInfo d)
        {
            string text = d.ViolationType + ": " + d.ViolationMessage;
            Debug.LogError("[eac] integrity violation " + text);
            switch (d.ViolationType)
            {
                case AntiCheatClientViolationType.ForbiddenToolDetected:
                case AntiCheatClientViolationType.ForbiddenModuleLoaded:
                case AntiCheatClientViolationType.CorruptedMemory:
                    Found(text);
                    break;
                default:
                    _damage = text;
                    Report();
                    break;
            }
        }
    }
}
#else
using UnityEngine;

namespace UberStrike.Realtime.NakamaAdapter
{
    static class EasyAntiCheat
    {
#if UNITY_EDITOR
        const string Platform = "editor";
#elif UNITY_WEBGL
        const string Platform = "web";
#elif UNITY_ANDROID
        const string Platform = "android";
#elif UNITY_IOS
        const string Platform = "ios";
#elif UNITY_STANDALONE_WIN
        const string Platform = "windows";
#else
        const string Platform = "other";
#endif

        public static bool Protected { get { return false; } }

        public static bool NotRunning { get { return false; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            NakamaPeer.AntiCheat = (peer, match, data) =>
            {
                _peer = peer;
                _match = match;
                peer.TellServerNoAntiCheat(match, data, Platform);
            };
        }

        static NakamaPeer _peer;
        static string _match;

        // our own checks (CheatDetection): the server kicks and saves it
        public static void ReportCheat(string text)
        {
            Debug.LogError("[eac] cheat found by the game: " + text);
            if (_peer != null)
                _peer.SendAntiCheat(_match, System.Text.Encoding.UTF8.GetBytes("\u0003" + text));
        }
    }
}
#endif
