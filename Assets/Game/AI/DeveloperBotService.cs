#if UNITY_EDITOR || DEBUG
using System.Collections.Generic;
using Fusion;
using HeroesOfDragonland.Teams;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    [DisallowMultipleComponent, RequireComponent(typeof(MultiplayerBootstrap))]
    public sealed class DeveloperBotService : MonoBehaviour
    {
        private sealed class Slot
        {
            internal int Key;
            internal TeamId Team;
            internal NetworkObject Avatar;
        }
        [SerializeField, Range(0, 5)] private int requestedBots;
        [SerializeField] private DeveloperBotDifficulty difficulty = DeveloperBotDifficulty.Standard;
        [SerializeField] private DeveloperBotTuning recruit = DeveloperBotTuning.Recruit();
        [SerializeField] private DeveloperBotTuning standard = new();
        [SerializeField] private DeveloperBotTuning veteran = DeveloperBotTuning.Veteran();
        internal DeveloperBotTuning Tuning => difficulty switch
        {
            DeveloperBotDifficulty.Recruit => recruit,
            DeveloperBotDifficulty.Veteran => veteran,
            _ => standard
        };
        private readonly List<Slot> slots = new List<Slot>();
        private MultiplayerBootstrap bootstrap;
        private float retryAt;
        public int RequestedBots => requestedBots;
        private int MaximumBots => bootstrap != null && bootstrap.SimulationSpectator ? 6 : 5;
        public System.Threading.Tasks.Task StartLocalMatch(bool fillLobby = false)
        {
            if (bootstrap.Running || bootstrap.Busy) return System.Threading.Tasks.Task.CompletedTask;
            if (fillLobby) SetBotCount(MaximumBots);
            return bootstrap.StartSession(GameMode.Single, "developer-bots");
        }
        public string Status { get; private set; } = "Host a match to spawn bots.";
        public IEnumerable<NetworkObject> Avatars
        {
            get { foreach (var slot in slots) if (slot.Avatar != null && slot.Avatar.IsValid) yield return slot.Avatar; }
        }
        public int SpawnedCount { get { int count = 0; foreach (var actor in Avatars) count++; return count; } }
        private void Awake()
        {
            bootstrap = GetComponent<MultiplayerBootstrap>();
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-hodrBots" && int.TryParse(args[i + 1], out int count)) requestedBots = Mathf.Clamp(count, 0, 5);
                if (args[i] == "-hodrBotDifficulty" && System.Enum.TryParse(args[i + 1], true, out DeveloperBotDifficulty value)
                    && System.Enum.IsDefined(typeof(DeveloperBotDifficulty), value)) difficulty = value;
            }
        }
        private void OnEnable() => GetComponent<MultiplayerBootstrap>().SessionStarted += OnSessionStarted;
        private void OnDisable()
        {
            GetComponent<MultiplayerBootstrap>().SessionStarted -= OnSessionStarted;
            ReleaseSession();
        }
        private void OnSessionStarted(NetworkRunner runner) { if (runner.IsServer) Reconcile(); }
        public bool SetBotCount(int count)
        {
            if (count < 0 || count > MaximumBots || (bootstrap.Running && !bootstrap.Runner.IsServer)) return false;
            requestedBots = count;
            if (bootstrap.Running) Reconcile();
            return true;
        }
        private void Update()
        {
            if (bootstrap.Busy || !bootstrap.Running || !bootstrap.Runner.IsServer || Time.unscaledTime < retryAt) return;
            retryAt = Time.unscaledTime + .5f;
            Reconcile();
        }
        private void Reconcile()
        {
            requestedBots = Mathf.Clamp(requestedBots, 0, MaximumBots);
            while (slots.Count > requestedBots)
            {
                var slot = slots[slots.Count - 1]; Despawn(slot);
                bootstrap.ReleaseBot(slot.Key); slots.RemoveAt(slots.Count - 1);
            }
            while (slots.Count < requestedBots)
            {
                int key = -100000 - slots.Count;
                if (!bootstrap.ReserveBot(key, out var team)) break;
                slots.Add(new Slot { Key = key, Team = team });
            }
            SpawnPending();
            Status = SpawnedCount + "/" + requestedBots + " bots / six total participants maximum";
        }
        internal void SpawnPending()
        {
            var runner = bootstrap.Runner;
            if (runner == null || !runner.IsRunning || !runner.IsServer) return;
            foreach (var slot in slots)
            {
                if (slot.Avatar != null && slot.Avatar.IsValid) continue;
                var spawn = GetComponent<TeamSpawnService>();
                if (spawn == null || !spawn.TryChooseSpawn(runner, slot.Team, null, out var position, out var rotation)) continue;
                int lane = 0;
                for (; lane < 3; lane++)
                {
                    bool used = false;
                    foreach (var actor in bootstrap.Avatars)
                    {
                        var player = actor.GetComponent<NetworkTestPlayer>();
                        if (player.Team == slot.Team && player.SpawnLane == lane) { used = true; break; }
                    }
                    if (!used) break;
                }
                try
                {
                    slot.Avatar = runner.Spawn(bootstrap.PlayerPrefab, position, rotation, PlayerRef.None, (r, obj) => {
                        slot.Avatar = obj; // Register before Spawned initializes progression.
                        obj.GetComponent<NetworkTestPlayer>().Initialize(slot.Team, bootstrap.NextParticipantNumber(), lane, true);
                    });
                    if (slot.Avatar == null) throw new System.InvalidOperationException("Bot spawn returned null.");
                }
                catch (System.Exception exception)
                {
                    Despawn(slot);
                    Debug.LogException(exception, this);
                }
            }
        }
        internal bool Contains(NetworkObject actor)
        {
            if (!isActiveAndEnabled || actor == null || actor.Runner != bootstrap.Runner || actor.InputAuthority != PlayerRef.None) return false;
            var player = actor.GetComponent<NetworkTestPlayer>();
            return player != null && player.IsBot && slots.Exists(slot => slot.Avatar == actor);
        }

        // A bot asks one teammate for help. Player commands reach every eligible ally except for loot.
        internal bool Share(NetworkTestPlayer sender, TeamPing ping)
        {
            if (!isActiveAndEnabled || !bootstrap.Running || sender.Runner != bootstrap.Runner ||
                !NetworkParticipant.IsAdmitted(sender.Object) || sender.Team != ping.Team ||
                sender.ParticipantNumber != ping.Source) return false;
            var match = NetworkMatchPacing.MatchFor(sender.Runner);
            if (match == null || !match.CanPlay || ping.Round != match.RoundNumber || ping.Expires <= sender.Runner.Tick.Raw) return false;
            bool human = !sender.IsBot;
            bool delivered = false;
            NetworkTestPlayer closest = null;
            float best = float.PositiveInfinity;
            foreach (var slot in slots)
            {
                if (slot.Team != ping.Team || slot.Avatar == sender.Object || !NetworkParticipant.IsAdmitted(slot.Avatar)) continue;
                var ally = slot.Avatar.GetComponent<NetworkTestPlayer>();
                if (ally.BotBrain == null || !ally.BotBrain.CanRespond(ping, human, out var distance)) continue;
                if (human && ping.Kind != TeamPingKind.Loot)
                {
                    ally.BotBrain.Receive(ping, true);
                    delivered = true;
                }
                else if (BotTeamRules.PreferResponder(distance, ally.SpawnLane, best, closest != null ? closest.SpawnLane : int.MaxValue))
                {
                    closest = ally;
                    best = distance;
                }
            }
            if (closest != null) closest.BotBrain.Receive(ping, human);
            return delivered || closest != null;
        }
        private void Despawn(Slot slot)
        {
            var actor = slot.Avatar; slot.Avatar = null;
            if (actor == null || !actor.IsValid) return;
            foreach (var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (actor.Runner.IsRunning && actor.Runner.IsServer) actor.Runner.Despawn(actor);
        }
        internal void ClearAvatars() { foreach (var slot in slots) Despawn(slot); }
        internal void ReleaseSession()
        {
            ClearAvatars();
            if (bootstrap != null) foreach (var slot in slots) bootstrap.ReleaseBot(slot.Key);
            slots.Clear();
        }
        private void OnGUI()
        {
            if (Application.isBatchMode || !HeroesOfDragonland.UI.DeveloperUiLayout.Visible) return;
            if (bootstrap.Running && GetComponent<MultiplayerLobbyPanel>() != null &&
                GetComponent<NetworkFortressSpawner>()?.Match?.State == MatchPhase.Lobby) return;
            var matrix = HeroesOfDragonland.UI.DeveloperUiLayout.Begin();
            GUILayout.BeginArea(new Rect(HeroesOfDragonland.UI.DeveloperUiLayout.Width - 376, 240, 360, 206), GUI.skin.box);
            DrawControls();
            GUILayout.EndArea();
            GUI.matrix = matrix;
        }

        internal void DrawControls()
        {
            GUILayout.Label("Developer bots (server controlled)");
            bool previous = GUI.enabled;
            GUI.enabled = !bootstrap.Busy && (!bootstrap.Running || bootstrap.Runner.IsServer);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("−", GUILayout.Width(35))) SetBotCount(Mathf.Max(0, requestedBots - 1));
            GUILayout.Label(requestedBots + " bots", GUILayout.Width(80));
            if (GUILayout.Button("+", GUILayout.Width(35))) SetBotCount(Mathf.Min(5, requestedBots + 1));
            if (GUILayout.Button("Fill 3v3"))
            {
                int humans = 0;
                if (bootstrap.Running) foreach (var player in bootstrap.Runner.ActivePlayers) humans++;
                SetBotCount(Mathf.Clamp(NetworkTeamRoster.PlayerCapacity - humans, 0, MaximumBots));
            }
            if (GUILayout.Button("Remove bots")) SetBotCount(0);
            GUILayout.EndHorizontal();
            difficulty = (DeveloperBotDifficulty)GUILayout.Toolbar((int)difficulty, new[] { "Recruit", "Standard", "Veteran" });
            if (!bootstrap.Running && GUILayout.Button("Start local match (no server connection)"))
                _ = StartLocalMatch();
            GUI.enabled = previous;
            GUILayout.Label(Status);
            GUILayout.Label("Bot AI and controls: Editor / Development Build only");
        }
    }
}
#else
namespace HeroesOfDragonland.Multiplayer
{
    // Keep the serialized scene component valid in release builds; no bot controls or AI are compiled.
    public sealed class DeveloperBotService : UnityEngine.MonoBehaviour { }
}
#endif
