using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using HeroesOfDragonland.Audio;
using HeroesOfDragonland.Platform;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.UI;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // No battlefield objects exist during matchmaking. Only the authenticated
    // sender can accept its slot and later acknowledge its local scene.
    internal sealed class MenuQueue : MonoBehaviour, INetworkRunnerCallbacks
    {
        internal const string Suffix = "-ready2";
        private const int Channel = 0x48445251;
        private readonly QueueRoster roster = new();
        private readonly byte[] token = new byte[32];
        private readonly CancellationTokenSource cancellation = new();
        private OnlineSessionKind kind;
        private NetworkRunner runner;
        private MultiplayerBootstrap battlefield;
        private LocalGameplayInputGate gate;
        private QueueView view;
        private QueueSnapshot state;
        private AsyncOperation scene;
        private Action<string, bool> onExit;
        private bool connecting, stopping, lost, dirty, started, acknowledged, retryJoin;
        private int sequence, submitted = -1;
        private double began, deadline, completed, readyUntil, freezeStarted, connectedAt;
        private AudioSource bell;
        private AudioClip chime;
        private bool notifyFound, joinTimedOut;
        private int evictedGeneration = -1;
        private static double Now => Time.realtimeSinceStartupAsDouble;

        internal static MenuQueue Begin(OnlineSessionKind kind, UnityEngine.UIElements.PanelSettings panel,
            Action<string, bool> onExit)
        {
            var root = new GameObject("3v3 matchmaking");
            DontDestroyOnLoad(root);
            var queue = root.AddComponent<MenuQueue>();
            queue.kind = kind;
            queue.onExit = onExit;
            if (!Application.isBatchMode)
            {
                queue.bell = root.AddComponent<AudioSource>();
                queue.bell.playOnAwake = false;
                queue.bell.spatialBlend = 0;
                queue.bell.clip = queue.chime = QueueChime.Create();
                queue.view = new QueueView(root, panel, kind, queue.Accept, queue.Cancel);
            }
            queue.began = Now;
            _ = queue.Connect();
            return queue;
        }

        private async Task Connect()
        {
            connecting = true;
            Application.runInBackground = true;
            try
            {
                using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(token);
                var transport = new GameObject("Multiplayer Runner");
                transport.transform.SetParent(transform, false);
                runner = transport.AddComponent<NetworkRunner>();
                runner.ProvideInput = true;
                runner.AddCallbacks(this);
                var result = await runner.StartGame(new StartGameArgs {
                    GameMode = GameMode.AutoHostOrClient,
                    PlayerCount = QueueRoster.Size,
                    EnableClientSessionCreation = true,
                    CustomLobbyName = OnlineMatchmaking.QueueName(kind) + Suffix,
                    SessionProperties = OnlineMatchmaking.QueueProperties(kind),
                    IsVisible = true,
                    ConnectionToken = token,
                    StartGameCancellationToken = cancellation.Token,
                    SceneManager = transport.AddComponent<NetworkSceneManagerDefault>()
                });
                if (!result.Ok)
                {
                    Debug.LogWarning("[Queue] " + result.ShutdownReason);
                    retryJoin = result.ShutdownReason is ShutdownReason.GameIsFull or ShutdownReason.GameClosed
                        or ShutdownReason.GameNotFound or ShutdownReason.ConnectionRefused;
                }
                lost |= !result.Ok;
                connectedAt = Now;
            }
            catch (Exception e)
            {
                if (!cancellation.IsCancellationRequested) Debug.LogWarning("[Queue] " + e.Message);
                lost = true;
            }
            finally { connecting = false; }
        }

        private void Cancel()
        {
            if (state?.Loading == true || stopping) return;
            cancellation.Cancel();
        }

        private void Accept()
        {
            if (state == null || !state.Confirming || Now >= readyUntil ||
                submitted == state.generation || stopping || lost || runner == null || !runner.IsRunning) return;
            submitted = state.generation;
            string name = ScoreboardRules.Nickname(GamePlatform.DisplayName);
            if (runner.IsServer) dirty |= roster.Accept(runner.LocalPlayer.RawEncoded, submitted, name, Now);
            else runner.SendReliableDataToServer(Command(submitted, false), Encoding.UTF8.GetBytes(name));
        }

        private static ReliableKey Command(int generation, bool loaded) =>
            ReliableKey.FromInts(Channel, generation, loaded ? 2 : 1, 0);

        public void OnReliableDataReceived(NetworkRunner source, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
        {
            if (source != runner || stopping || data.Length == 0) return;
            if (source.IsServer)
            {
                if (data.Length > 112) return;
                int generation = roster.Generation;
                if (key.Equals(Command(generation, false)) && !roster.Loading)
                    dirty |= roster.Accept(player.RawEncoded, generation, Encoding.UTF8.GetString(data), Now);
                else if (key.Equals(Command(generation, true)) && data.Length == 1)
                    dirty |= roster.MarkLoaded(player.RawEncoded, generation, Now);
                return;
            }
            // In Host mode reliable data on clients comes from the server.
            if (data.Length > 4096) return;
            try
            {
                var next = JsonUtility.FromJson<QueueSnapshot>(Encoding.UTF8.GetString(data));
                if (next != null && next.sequence > sequence && key.Equals(SnapshotKey(next.sequence))
                    && next.ValidFor(source.LocalPlayer.RawEncoded))
                {
                    sequence = next.sequence;
                    Apply(next);
                }
            }
            catch (ArgumentException) { lost = true; }
        }

        private static ReliableKey SnapshotKey(int serial) => ReliableKey.FromInts(Channel, 0, 3, serial);

        private void Publish()
        {
            dirty = false;
            var next = roster.Snapshot(++sequence, Now);
            Apply(next);
            if (runner.SessionInfo.IsValid) runner.SessionInfo.IsVisible = next.members.Length < QueueRoster.Size;
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(next));
            foreach (var peer in runner.ActivePlayers)
                if (peer != runner.LocalPlayer) runner.SendReliableDataToPlayer(peer, SnapshotKey(sequence), bytes);
        }

        private void Apply(QueueSnapshot next)
        {
            if (next.Confirming)
            {
                bool fresh = state == null || state.generation != next.generation;
                double limit = runner.IsServer ? roster.Deadline : Now + next.remaining;
                readyUntil = fresh ? limit : Math.Min(readyUntil, limit);
                notifyFound |= fresh;
            }
            else notifyFound = false;
            if (next.Loading)
            {
                double limit = Now + next.remaining;
                deadline = deadline == 0 ? limit : Math.Min(deadline, limit);
                if (next.Complete && completed == 0) completed = Now;
            }
            state = next;
        }

        private void Update()
        {
            if (stopping) return;
            try { Advance(); }
            catch (Exception e) { Debug.LogException(e, this); _ = Stop(true); }
        }

        private void Advance()
        {
            if (connecting)
            {
                view?.Search(null, false, Now - began);
                if (Now - began > 45 && !cancellation.IsCancellationRequested)
                {
                    joinTimedOut = true;
                    cancellation.Cancel();
                }
                return;
            }
            if (cancellation.IsCancellationRequested) { _ = Stop(false); return; }
            if (lost || runner == null || !runner.IsRunning)
            {
                bool missed = state?.Confirming == true && submitted != state.generation && Now >= readyUntil - 1;
                _ = Stop(!missed && (retryJoin || state != null), missed);
                return;
            }
            if (runner.IsServer && dirty) Publish();
            if (state == null && Now - connectedAt > 12) { _ = Stop(true); return; }
            if (state?.Confirming == true)
            {
                if (notifyFound && bell != null) QueueChime.Play(bell);
                notifyFound = false;
                bool responded = submitted == state.generation;
                // Only the host expires the roster. A client that has already
                // accepted waits for the final snapshot even at the deadline.
                if (runner.IsServer && roster.ReadyExpired(Now) && responded && evictedGeneration != state.generation)
                {
                    // Keep the five remaining peers together, even if a silent
                    // client never calls Cancel. Never mutate ActivePlayers in place.
                    evictedGeneration = state.generation;
                    var missing = new List<PlayerRef>();
                    foreach (var peer in runner.ActivePlayers)
                    {
                        int index = Array.IndexOf(state.members, peer.RawEncoded);
                        if (peer != runner.LocalPlayer && index >= 0 && string.IsNullOrEmpty(state.names[index]))
                            missing.Add(peer);
                    }
                    foreach (var peer in missing) runner.Disconnect(peer);
                    return;
                }
                if (Now >= readyUntil + (responded ? 3 : 0))
                {
                    _ = Stop(responded, !responded);
                    return;
                }
            }
            var match = battlefield != null ? battlefield.GetComponent<NetworkFortressSpawner>()?.Match : null;
#if UNITY_EDITOR || DEBUG
            if (MenuQueueProbe.Selection != null && state != null)
            {
                MenuQueueProbe.Observe(kind, state, match);
                if (state.Confirming)
                {
                    if (MenuQueueProbe.Decline && state.accepted == QueueRoster.Size - 1) Cancel();
                    else if (!MenuQueueProbe.SkipReady) Accept();
                }
            }
#endif
            if (state == null || !state.Loading)
            {
                view?.Search(state, state != null && submitted == state.generation, Now - began, readyUntil - Now);
                return;
            }

            if (match != null && match.Object != null && match.Object.IsValid)
            {
                if (match.State == MatchPhase.Playing)
                {
                    battlefield.EnterQueueGameplay();
                    gate?.SetBlocked(this, false);
                    runner.RemoveCallbacks(this);
                    stopping = true;
                    Destroy(gameObject);
                    return;
                }
                if (match.State == MatchPhase.ReturningToLobby || match.PreparationError.ToString().Length != 0)
                { _ = Stop(true); return; }
                if (match.State == MatchPhase.Starting)
                {
                    if (freezeStarted == 0) freezeStarted = Now;
                    if (Now - freezeStarted > QueueRoster.FreezeSeconds + 15) { _ = Stop(true); return; }
                    view?.Freeze(match.SecondsRemaining);
                    return;
                }
            }
            // Only the host decides the 120s cutoff. Allow the last reliable
            // acknowledgement to reach other peers before their watchdog fires.
            bool expired = runner.IsServer ? roster.Expired(Now) : !state.Complete && Now >= deadline + 3;
            if (expired || (state.Complete && Now - completed > 30))
            { _ = Stop(true); return; }

            if (scene == null)
            {
                view?.Load(state, deadline - Now, false, 0, runner.LocalPlayer.RawEncoded);
                scene = MenuSessionRoute.EnterQueue(Attach);
                if (scene == null) _ = Stop(true);
                return;
            }
            view?.Load(state, deadline - Now, battlefield != null, scene.progress, runner.LocalPlayer.RawEncoded);
            if (battlefield == null) return;
            if (!acknowledged)
            {
#if UNITY_EDITOR || DEBUG
                if (MenuQueueProbe.Stall) return;
#endif
                acknowledged = true;
                if (runner.IsServer) dirty |= roster.MarkLoaded(runner.LocalPlayer.RawEncoded, state.generation, Now);
                else runner.SendReliableDataToServer(Command(state.generation, true), new byte[] { 1 });
            }
            // Even the last player to load sees the flight and both teams.
            if (runner.IsServer && state.Complete && !started && Now - completed >= 3)
            {
                started = true;
                battlefield.StartQueueWorld(state.members);
            }
        }

        private Task Attach(MultiplayerBootstrap bootstrap)
        {
            bootstrap.QueueIntro = true;
            if (stopping || lost || runner == null || !runner.IsRunning) return Task.CompletedTask;
            battlefield = bootstrap;
            gate = bootstrap.GetComponent<LocalGameplayInputGate>();
            gate?.SetBlocked(this, true);
            try { bootstrap.AttachQueue(runner, kind, token); }
            catch (Exception e) { Debug.LogException(e, this); lost = true; }
            return Task.CompletedTask;
        }

        private async Task Stop(bool retry, bool missed = false)
        {
            if (stopping) return;
            stopping = true;
            try
            {
                if (runner != null) runner.RemoveCallbacks(this);
                if (battlefield != null && battlefield.Runner != null) await battlefield.Disconnect();
                else if (runner != null) await runner.Shutdown();
            }
            catch (Exception e) { Debug.LogWarning("[Queue] " + e.Message); }
            if (this == null || !Application.isPlaying) return;
            while (MenuSessionRoute.Loading && Application.isPlaying) await Task.Yield();
            if (this == null || !Application.isPlaying) return;
            if (MenuSessionRoute.AtMenu)
            {
#if UNITY_EDITOR || DEBUG
                MenuQueueProbe.Exit(missed, cancellation.IsCancellationRequested);
#endif
                onExit?.Invoke(missed ? L.Tr("Ready check expired.") :
                    !retry && (joinTimedOut || !cancellation.IsCancellationRequested) ? L.Tr("Could not connect to Photon. Check your internet connection and DNS, then retry.") : "", retry);
            }
            else MenuSessionRoute.RestartQueue(kind);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (chime != null) Destroy(chime);
            cancellation.Dispose();
        }

        public void OnPlayerJoined(NetworkRunner source, PlayerRef player)
        {
            if (source != runner || !source.IsServer || stopping) return;
            dirty |= roster.Change(player.RawEncoded, true, Now);
        }
        public void OnPlayerLeft(NetworkRunner source, PlayerRef player)
        {
            if (source != runner || !source.IsServer || stopping) return;
            if (roster.Loading)
            {
                var match = battlefield != null ? battlefield.GetComponent<NetworkFortressSpawner>()?.Match : null;
                if (match == null || match.Object == null || !match.Object.IsValid || match.State != MatchPhase.Playing)
                    lost = true;
            }
            else dirty |= roster.Change(player.RawEncoded, false, Now);
        }
        public void OnConnectRequest(NetworkRunner source, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (battlefield != null) return;
            if (stopping || roster.Count >= QueueRoster.Size) request.Refuse();
            else request.Accept();
        }
        public void OnShutdown(NetworkRunner source, ShutdownReason reason) => lost = true;
        public void OnDisconnectedFromServer(NetworkRunner source, NetDisconnectReason reason) => lost = true;
        public void OnHostMigration(NetworkRunner source, HostMigrationToken token) => lost = true;
        public void OnInput(NetworkRunner source, NetworkInput input)
        {
            if (battlefield == null) input.Set(new NetworkPlayerInput { HasSample = true, SuppressAttacks = true });
        }
        public void OnInputMissing(NetworkRunner source, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner source) { }
        public void OnConnectFailed(NetworkRunner source, NetAddress address, NetConnectFailedReason reason) { }
        public void OnSceneLoadDone(NetworkRunner source) { }
        public void OnSceneLoadStart(NetworkRunner source) { }
        public void OnSessionListUpdated(NetworkRunner source, List<SessionInfo> sessions) { }
        public void OnCustomAuthenticationResponse(NetworkRunner source, Dictionary<string, object> data) { }
#pragma warning disable CS0618
        public void OnUserSimulationMessage(NetworkRunner source, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnObjectExitAOI(NetworkRunner source, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner source, NetworkObject obj, PlayerRef player) { }
        public void OnReliableDataProgress(NetworkRunner source, PlayerRef player, ReliableKey key, float progress) { }
    }
}
