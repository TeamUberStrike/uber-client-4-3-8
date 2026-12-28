using System;
using System.Collections.Generic;
using System.Security.Authentication;
using System.Threading.Tasks;
using Nakama;

namespace UberStrike.Realtime.NakamaAdapter
{
    public struct NakamaIdentity
    {
        public int Cmid;
        public int Access;
        public string Name;
    }

    // What NakamaLink needs from the host (Unity: NakamaSession; tests/CI: plain .NET).
    public interface INakamaPlatform
    {
        IClient NewClient(NakamaConfig cfg);
        ISocket NewSocket(IClient client);

        // socket closed and dropped by the link (Unity: destroy its [Nakama Socket] GameObject)
        void ReleaseSocket(ISocket socket);

        // runs socket events on the thread that owns the link (Unity: already main thread)
        void Post(Action action);

        long NowMs();
        NakamaIdentity Identity();

        // non-empty overrides every other token source
        string TokenOverride(int cmid);
        string WebToken();

        void SessionReplaced(string message);
        void Log(string message);
        void Warn(string message);
    }

    // One IClient/ISession/ISocket for the whole game; NakamaPeers (Comm, Lobby, Game, probes) attach to it.
    // Single-threaded: call from the owner thread; async continuations and socket events come back via Post.
    public sealed class NakamaLink : INakamaLink
    {
        public const int NotificationSingleSocket = -7;
        public const int NotificationUserBanned = -8;
        public const int FirstSyncTimeoutMs = 2000;
        // game match kicks heartbeat members after 10 s silence (Go game.SilenceTicks)
        public const int HeartbeatMs = 3000;
        public const int HostRefreshMs = 45000;
        public const int HostTicketTimeoutMs = 10000;

        readonly NakamaConfig _cfg;
        readonly INakamaPlatform _platform;
        readonly Func<string, Task<string>> _hostTicket;
        readonly NakamaClock _clock = new NakamaClock();
        readonly HashSet<ILinkPeer> _peers = new HashSet<ILinkPeer>();
        readonly Dictionary<ILinkPeer, Action<LinkResult>> _waiting = new Dictionary<ILinkPeer, Action<LinkResult>>();
        readonly Dictionary<string, ILinkPeer> _routes = new Dictionary<string, ILinkPeer>();
        readonly HashSet<ISocket> _live = new HashSet<ISocket>();

        IClient _client;
        string _clientEndpoint;
        string _loggedEndpoint;
        ISession _session;
        ISocket _socket;
        string _selfSession;
        int _authCmid;
        int _epoch;
        bool _connecting;
        bool _pingInFlight;
        long _nextPing;
        long _nextBeat;
        long _emptySince = -1;
        long _authRetryAt;
        int _authFailures;
        long _nextHostRefresh;
        bool _hostRefreshInFlight;

        public NakamaLink(NakamaConfig cfg, INakamaPlatform platform, Func<string, Task<string>> hostTicket = null)
        {
            if (platform == null)
                throw new ArgumentNullException("platform");
            _cfg = cfg ?? new NakamaConfig();
            _platform = platform;
            if (_cfg.IsHost && hostTicket == null)
                throw new ArgumentNullException("hostTicket");
            _hostTicket = hostTicket;
        }

        public NakamaConfig Config { get { return _cfg; } }
        public bool IsReady { get { return _socket != null && _socket.IsConnected && !_connecting; } }
        public bool IsConnecting { get { return _connecting; } }
        public int AttachedPeers { get { return _peers.Count; } }
        public int LiveSockets { get { return _live.Count; } }
        public int AuthenticatedCmid { get { return _authCmid; } }
        public NakamaClock Clock { get { return _clock; } }
        public ISession Session { get { return _session; } }

        long Now { get { return _platform.NowMs(); } }

        // INakamaLink

        public int ServerTimeMs { get { return _clock.Synced ? _clock.ServerTime(Now) : (int)(Now & int.MaxValue); } }
        public int RoundTripTime { get { return _clock.RoundTripTime; } }
        public int RoundTripTimeVariance { get { return _clock.RoundTripTimeVariance; } }

        public void SyncClock()
        {
            _nextPing = 0;
        }

        public void Attach(ILinkPeer peer, string appName, Action<LinkResult> ready)
        {
            _peers.Add(peer);
            _emptySince = -1;

            int cmid = ParseCmid(appName);
            bool sameIdentity = cmid <= 0 || cmid == _authCmid;
            if (IsReady && sameIdentity)
            {
                ready(LinkResult.Success);
                return;
            }

            _waiting[peer] = ready;
            if (IsReady)
            {
                _platform.Log("[nakama] identity changed " + _authCmid + " -> " + cmid + ", reconnecting");
                _session = null;
                CloseSocket("identity changed");
            }
            if (!_connecting)
                Connect(cmid);
        }

        public void Detach(ILinkPeer peer)
        {
            _peers.Remove(peer);
            _waiting.Remove(peer);

            List<string> drop = null;
            foreach (KeyValuePair<string, ILinkPeer> r in _routes)
                if (r.Value == peer)
                    (drop ?? (drop = new List<string>())).Add(r.Key);
            if (drop != null)
                foreach (string m in drop)
                    _routes.Remove(m);

            if (_peers.Count == 0)
                _emptySince = Now;
        }

        public void Rpc(string id, string payload, Action<string, string> done)
        {
            ISocket s = _socket;
            if (s == null || !s.IsConnected)
            {
                // Auto-connect on demand: otherwise a not-connected link fails RPCs silently
                // ("Server is not reachable" on the Play page) and never dials, so a wrong
                // endpoint/TLS setup produces no logs and no errors.
                if (!_connecting)
                    Connect(0);
                done(null, "not connected");
                return;
            }
            RunRpc(s, id, payload, done);
        }

        public void JoinMatch(ILinkPeer peer, string matchId, Action<string> done)
        {
            ISocket s = _socket;
            if (s == null || !s.IsConnected)
            {
                if (!_connecting)
                    Connect(0);
                done("not connected");
                return;
            }
            _routes[matchId] = peer;
            RunJoin(s, peer, matchId, done);
        }

        public void LeaveMatch(ILinkPeer peer, string matchId, Action<string> done)
        {
            ILinkPeer owner;
            if (_routes.TryGetValue(matchId, out owner) && owner == peer)
                _routes.Remove(matchId);

            ISocket s = _socket;
            if (s == null || !s.IsConnected)
            {
                done(null);
                return;
            }
            RunLeave(s, matchId, done);
        }

        public bool Send(string matchId, long opCode, byte[] data)
        {
            ISocket s = _socket;
            if (s == null || !s.IsConnected)
                return false;

            Observe(s.SendMatchStateAsync(matchId, opCode, data), "send op " + opCode);
            return true;
        }

        // host

        public void Tick()
        {
            if (!IsReady)
                return;

            long now = Now;
            if (_cfg.IsHost && !_hostRefreshInFlight && now >= _nextHostRefresh)
                RefreshHost();
            if (!IsReady)
                return;
            if (!_pingInFlight && now >= _nextPing)
                Ping();

            if (now >= _nextBeat)
            {
                _nextBeat = now + HeartbeatMs;
                Heartbeat();
            }

            if (_peers.Count == 0 && _emptySince >= 0 && now - _emptySince >= _cfg.CloseGraceMs)
            {
                _emptySince = -1;
                CloseSocket("idle");
            }
        }

        public void Shutdown()
        {
            _waiting.Clear();
            ++_epoch;
            _connecting = false;
            CloseSocket("quit");
            if (_cfg.IsHost)
            {
                _session = null;
                DropPeers(false, "quit");
            }
        }

        public static Task<string> RequestHostTicket(INakamaLink central, string hostId)
        {
            if (central == null)
                throw new ArgumentNullException("central");
            var source = new TaskCompletionSource<string>();
            central.Rpc("host_ticket", new NakamaJsonWriter().Str("host_id", hostId).End(), (reply, err) =>
            {
                if (err != null)
                {
                    source.TrySetException(new LinkException(LinkFailure.NoToken, "central host_ticket failed"));
                    return;
                }
                try
                {
                    string ticket = NakamaJson.Str(NakamaJson.ParseObject(reply), "ticket");
                    CheckHostTicket(ticket);
                    source.TrySetResult(ticket);
                }
                catch (Exception e) { source.TrySetException(e); }
            });
            return source.Task;
        }

        // config endpoint changed (web row): unused client/session dropped, open socket keeps its node until it closes
        public void Retarget()
        {
            string ep = _cfg.Endpoint;
            if (ep != _loggedEndpoint)
            {
                _loggedEndpoint = ep;
                _platform.Log("[nakama] endpoint " + ep + " (" + _cfg.Origin + ")");
            }
            if (_client == null || ep == _clientEndpoint || _socket != null || _connecting)
                return;
            _client = null;
            _clientEndpoint = null;
            _session = null;
        }

        // connect

        async void Connect(int cmidHint)
        {
            _connecting = true;
            int epoch = ++_epoch;
            ISocket socket = null;
            LinkResult result;

            try
            {
                if (Now < _authRetryAt)
                    throw new LinkException(LinkFailure.AuthRejected, "login rejected, retry in " + ((_authRetryAt - Now) / 1000 + 1) + " s");

                NakamaIdentity id = Identity();
                int cmid = cmidHint > 0 ? cmidHint : id.Cmid;

                if (_client == null || _clientEndpoint != _cfg.Endpoint)
                {
                    if (_client != null)
                        _session = null;
                    _client = _platform.NewClient(_cfg);
                    _clientEndpoint = _cfg.Endpoint;
                }

                DateTime soon = DateTime.UtcNow.AddMinutes(1);
                if (!_cfg.IsHost && _session != null && (cmid <= 0 || _authCmid == cmid) && _session.HasExpired(soon) && !_session.HasRefreshExpired(soon))
                {
                    try
                    {
                        ISession refreshed = await _client.SessionRefreshAsync(_session, null, new RetryConfiguration(250, 1));
                        if (epoch != _epoch)
                            return;
                        _session = refreshed;
                    }
                    catch (Exception e)
                    {
                        _platform.Warn("[nakama] session refresh failed, logging in again: " + Message(e));
                        _session = null;
                    }
                }

                if (_cfg.IsHost || _session == null || (cmid > 0 && _authCmid != cmid) || _session.HasExpired(soon))
                {
                    if (cmid <= 0)
                        cmid = _authCmid;
                    long requested = Now;
                    string token = _cfg.IsHost ? await FreshHostTicket() : ResolveToken(cmid, id);
                    if (epoch != _epoch)
                        return;
                    _session = null;
                    var vars = new Dictionary<string, string> { { "token", token } };
                    ISession session = await _client.AuthenticateCustomAsync(token, null, true, vars, new RetryConfiguration(250, 1));
                    if (epoch != _epoch)
                        return;
                    _session = session;
                    _authCmid = SessionCmid(session, cmid);
                    _authFailures = 0;
                    _nextHostRefresh = requested + HostRefreshMs;
                }

                socket = _platform.NewSocket(_client);
                _live.Add(socket);
                Wire(socket);
                await socket.ConnectAsync(_session, false, _cfg.ConnectTimeoutSec);
                if (epoch != _epoch)
                {
                    CloseAndRelease(socket, "close stale socket");
                    return;
                }

                _socket = socket;
                _clock.Reset();
                await FirstSync(socket);
                if (_socket != socket || !socket.IsConnected)
                    throw new LinkException(LinkFailure.Closed, "socket closed during first sync");
                result = LinkResult.Success;
                _platform.Log("[nakama] connected " + _cfg.Endpoint + " as cmid " + _authCmid + ", rtt " + _clock.RoundTripTime + " ms");
            }
            catch (Exception e)
            {
                if (epoch != _epoch)
                {
                    if (socket != null)
                        CloseAndRelease(socket, "close stale socket");
                    return;
                }
                result = Classify(e);
                if (result.Failure == LinkFailure.AuthRejected && !(e is LinkException))
                {
                    _session = null;
                    _authFailures++;
                    _authRetryAt = Now + Math.Min(30000, 1000L << Math.Min(_authFailures, 5));
                }
                if (socket != null && _socket == socket)
                    _socket = null;
                if (socket != null)
                    CloseAndRelease(socket, "close failed socket");
                _platform.Warn("[nakama] connect to " + _cfg.Endpoint + " failed (" + result.Failure + "): " + result.Message);
            }

            if (epoch != _epoch)
                return;
            _connecting = false;

            var waiting = new List<KeyValuePair<ILinkPeer, Action<LinkResult>>>(_waiting);
            _waiting.Clear();
            foreach (KeyValuePair<ILinkPeer, Action<LinkResult>> w in waiting)
            {
                if (!result.Ok)
                    _peers.Remove(w.Key);
                w.Value(result);
            }
            if (_peers.Count == 0)
                _emptySince = Now;
        }

        async Task FirstSync(ISocket s)
        {
            long c = Now;
            Task<IApiRpc> rpc = s.RpcAsync(NakamaFraming.RpcTime, NakamaFraming.TimeRequest(c));
            if (await Task.WhenAny(rpc, Task.Delay(FirstSyncTimeoutMs)) != rpc)
            {
                Observe(rpc, "first uber_time");
                _platform.Warn("[nakama] first uber_time timed out");
                return;
            }
            try
            {
                AddTimeSample(c, rpc.Result.Payload);
            }
            catch (Exception e)
            {
                _platform.Warn("[nakama] first uber_time failed: " + Message(e));
            }
            _nextPing = Now + _cfg.TimePingMs;
        }

        static void CheckHostTicket(string ticket)
        {
            if (string.IsNullOrEmpty(ticket) || ticket.Length > 2048 || !ticket.StartsWith("uh1.", StringComparison.Ordinal))
                throw new LinkException(LinkFailure.NoToken, "central returned no host ticket");
        }

        async Task<string> FreshHostTicket()
        {
            Task<string> pending = _hostTicket(_cfg.HostId);
            if (pending == null)
                throw new LinkException(LinkFailure.NoToken, "central returned no host ticket");
            if (await Task.WhenAny(pending, Task.Delay(HostTicketTimeoutMs)) != pending)
            {
                Observe(pending, "host_ticket");
                throw new TimeoutException("host_ticket timed out");
            }
            string ticket = await pending;
            CheckHostTicket(ticket);
            return ticket;
        }

        async void RefreshHost()
        {
            ISocket socket = _socket;
            int epoch = _epoch;
            long requested = Now;
            _hostRefreshInFlight = true;
            try
            {
                string ticket = await FreshHostTicket();
                if (epoch != _epoch || socket != _socket)
                    return;
                Task<IApiRpc> pending = socket.RpcAsync("host_refresh", new NakamaJsonWriter().Str("ticket", ticket).End());
                if (await Task.WhenAny(pending, Task.Delay(HostTicketTimeoutMs)) != pending)
                {
                    Observe(pending, "host_refresh");
                    throw new TimeoutException("host_refresh timed out");
                }
                IApiRpc reply = await pending;
                if (epoch != _epoch || socket != _socket)
                    return;
                long expiry = NakamaJson.Long(NakamaJson.ParseObject(reply.Payload), "exp", 0);
                if (expiry <= (DateTime.UtcNow.Ticks - 621355968000000000L) / TimeSpan.TicksPerSecond)
                    throw new FormatException("host_refresh returned expired ticket");
                _nextHostRefresh = requested + HostRefreshMs;
            }
            catch (Exception)
            {
                if (epoch == _epoch && socket == _socket)
                {
                    _session = null;
                    CloseSocket("host ticket refresh failed");
                }
            }
            finally
            {
                if (epoch == _epoch)
                    _hostRefreshInFlight = false;
            }
        }

        string ResolveToken(int cmid, NakamaIdentity id)
        {
            string t = _platform.TokenOverride(cmid);
            if (!string.IsNullOrEmpty(t))
                return t;

            if (_cfg.DevAuth)
            {
                if (cmid <= 0)
                    throw new LinkException(LinkFailure.NoToken, "dev auth needs a logged-in cmid");
                return DevToken(cmid, id.Access, id.Name);
            }

            t = _platform.WebToken();
            if (!string.IsNullOrEmpty(t))
                return t;
            if (!string.IsNullOrEmpty(_cfg.Token))
                return _cfg.Token;
            throw new LinkException(LinkFailure.NoToken, "no login token: set NakamaSession.WebToken after web login (Q2), -nakamatoken, or -nakamadev against a UBER_DEV_AUTH=true node");
        }

        // dev:<cmid>:<access>:<name>, Go auth.ParseDevToken (access 0..10, name 1..64)
        public static string DevToken(int cmid, int access, string name)
        {
            name = string.IsNullOrEmpty(name) ? "" : name.Trim();
            if (name.Length == 0)
                name = "Player" + cmid;
            if (name.Length > 64)
                name = name.Substring(0, 64).Trim();
            return "dev:" + cmid + ":" + Math.Max(0, Math.Min(10, access)) + ":" + name;
        }

        NakamaIdentity Identity()
        {
            try { return _platform.Identity(); }
            catch (Exception) { return new NakamaIdentity(); }
        }

        // cmid the Go auth hook put in the session vars (server-checked), else what we asked for
        static int SessionCmid(ISession s, int fallback)
        {
            string v;
            int cmid;
            if (s != null && s.Vars != null && s.Vars.TryGetValue("cmid", out v) && int.TryParse(v, out cmid) && cmid > 0)
                return cmid;
            return fallback;
        }

        static int ParseCmid(string appName)
        {
            int cmid;
            return int.TryParse(appName, out cmid) ? cmid : 0;
        }

        // socket events

        void Wire(ISocket s)
        {
            s.Closed += reason => _platform.Post(() => OnClosed(s, reason));
            s.ReceivedMatchState += st => _platform.Post(() => OnMatchState(s, st));
            s.ReceivedMatchPresence += ev => _platform.Post(() => OnMatchPresence(s, ev));
            s.ReceivedNotification += n => _platform.Post(() => OnNotification(s, n));
            s.ReceivedError += e => _platform.Post(() => { if (s == _socket) _platform.Warn("[nakama] socket error: " + e.Message); });
        }

        void OnClosed(ISocket s, string reason)
        {
            if (s != _socket)
                return;

            _socket = null;
            _platform.Log("[nakama] socket closed by server: " + reason);
            Release(s);
            DropPeers(true, reason);

            if (_waiting.Count > 0 && !_connecting)
                Connect(0);
        }

        // socket already detached: tell every attached (not waiting) peer, forget routes
        void DropPeers(bool byServer, string reason)
        {
            _routes.Clear();
            _selfSession = null;
            _pingInFlight = false;
            _hostRefreshInFlight = false;
            if (_cfg.IsHost)
                _session = null;

            var peers = new List<ILinkPeer>();
            foreach (ILinkPeer p in _peers)
                if (!_waiting.ContainsKey(p))
                    peers.Add(p);
            foreach (ILinkPeer p in peers)
                _peers.Remove(p);
            foreach (ILinkPeer p in peers)
                p.OnLinkClosed(byServer, reason);
        }

        void OnMatchState(ISocket s, IMatchState st)
        {
            ILinkPeer peer;
            if (s == _socket && st != null && st.MatchId != null && _routes.TryGetValue(st.MatchId, out peer))
                peer.OnMatchData(st.MatchId, st.OpCode, st.State);
        }

        void OnMatchPresence(ISocket s, IMatchPresenceEvent ev)
        {
            if (s != _socket || ev == null || ev.MatchId == null || _selfSession == null)
                return;

            foreach (IUserPresence p in ev.Leaves)
            {
                if (p == null || p.SessionId != _selfSession)
                    continue;
                ILinkPeer peer;
                if (_routes.TryGetValue(ev.MatchId, out peer))
                {
                    _routes.Remove(ev.MatchId);
                    peer.OnMatchLeft(ev.MatchId);
                }
                return;
            }
        }

        void OnNotification(ISocket s, IApiNotification n)
        {
            if (s != _socket || n == null || _cfg.IsHost)
                return;

            string msg = null;
            if (n.Code == NotificationSingleSocket)
                msg = "You have been disconnected because your account logged in somewhere else.";
            else if (n.Code == NotificationUserBanned)
                msg = "You have been disconnected. Your account has been banned.";
            if (msg == null)
                return;

            _platform.Warn("[nakama] notification " + n.Code + " " + n.Subject);
            _platform.SessionReplaced(msg);
        }

        // async helpers: result first, callback outside the try

        async void RunRpc(ISocket s, string id, string payload, Action<string, string> done)
        {
            string reply = null, err = null;
            try
            {
                IApiRpc r = await s.RpcAsync(id, payload);
                reply = r != null && r.Payload != null ? r.Payload : "";
            }
            catch (Exception e)
            {
                err = Message(e);
            }
            done(reply, err);
        }

        async void RunJoin(ISocket s, ILinkPeer peer, string matchId, Action<string> done)
        {
            string err = null;
            try
            {
                IMatch m = await s.JoinMatchAsync(matchId);
                if (m != null && m.Self != null)
                    _selfSession = m.Self.SessionId;
            }
            catch (Exception e)
            {
                err = Message(e);
                ILinkPeer owner;
                if (_routes.TryGetValue(matchId, out owner) && owner == peer)
                    _routes.Remove(matchId);
            }
            done(err);
        }

        async void RunLeave(ISocket s, string matchId, Action<string> done)
        {
            string err = null;
            try
            {
                await s.LeaveMatchAsync(matchId);
            }
            catch (Exception e)
            {
                err = Message(e);
            }
            done(err);
        }

        void Ping()
        {
            ISocket s = _socket;
            long c = Now;
            _pingInFlight = true;
            RunRpc(s, NakamaFraming.RpcTime, NakamaFraming.TimeRequest(c), (reply, err) =>
            {
                if (s != _socket)
                    return;
                _pingInFlight = false;
                _nextPing = Now + _cfg.TimePingMs;
                if (err == null)
                    AddTimeSample(c, reply);
            });
        }

        void AddTimeSample(long sent, string reply)
        {
            long echo;
            int serverMs;
            if (NakamaFraming.TryParseTimeReply(reply, out echo, out serverMs) && echo == sent)
                _clock.AddSample(sent, Now, serverMs);
        }

        void CloseSocket(string why)
        {
            ISocket s = _socket;
            if (s == null)
                return;

            _socket = null;
            ++_epoch;
            _connecting = false;
            _platform.Log("[nakama] closing socket: " + why);
            CloseAndRelease(s, "close");
            DropPeers(false, why);
        }

        // op 82 [2][4] to every joined game room
        void Heartbeat()
        {
            List<string> rooms = null;
            foreach (KeyValuePair<string, ILinkPeer> r in _routes)
                if (r.Value.InGameRoom(r.Key))
                    (rooms ?? (rooms = new List<string>())).Add(r.Key);
            if (rooms != null)
                foreach (string m in rooms)
                    Send(m, NakamaFraming.OpToServer, NakamaFraming.Heartbeat());
        }

        // one ReleaseSocket per NewSocket, after close (continuation on the owner thread)
        async void CloseAndRelease(ISocket s, string what)
        {
            try
            {
                await s.CloseAsync();
            }
            catch (Exception e)
            {
                _platform.Warn("[nakama] " + what + " failed: " + Message(e));
            }
            Release(s);
        }

        void Release(ISocket s)
        {
            if (!_live.Remove(s))
                return;
            try { _platform.ReleaseSocket(s); }
            catch (Exception e) { _platform.Warn("[nakama] release socket: " + Message(e)); }
        }

        void Observe(Task t, string what)
        {
            INakamaPlatform p = _platform;
            t.ContinueWith(x => p.Warn("[nakama] " + what + " failed: " + Message(x.Exception)), TaskContinuationOptions.OnlyOnFaulted);
        }

        public static LinkResult Classify(Exception e)
        {
            Exception root = e;
            var agg = e as AggregateException;
            if (agg != null && agg.InnerException != null)
                root = agg.InnerException;

            var link = root as LinkException;
            if (link != null)
                return LinkResult.Fail(link.Failure, link.Message);

            var api = root as ApiResponseException;
            if (api != null)
            {
                if (api.StatusCode == 401 || api.StatusCode == 403 || api.GrpcStatusCode == 16 || api.GrpcStatusCode == 7)
                    return LinkResult.Fail(LinkFailure.AuthRejected, api.Message);
                return LinkResult.Fail(LinkFailure.Unreachable, api.Message);
            }

            for (Exception x = root; x != null; x = x.InnerException)
                if (x is AuthenticationException)
                    return LinkResult.Fail(LinkFailure.Tls, x.Message);

            if (root is TaskCanceledException || root is OperationCanceledException || root is TimeoutException)
                return LinkResult.Fail(LinkFailure.Timeout, Message(root));

            return LinkResult.Fail(LinkFailure.Unreachable, Message(root));
        }

        static string Message(Exception e)
        {
            var agg = e as AggregateException;
            if (agg != null && agg.InnerException != null)
                e = agg.InnerException;
            return e == null ? "unknown" : e.GetType().Name + ": " + e.Message;
        }
    }

    public sealed class LinkException : Exception
    {
        public readonly LinkFailure Failure;

        public LinkException(LinkFailure failure, string message) : base(message)
        {
            Failure = failure;
        }
    }
}
