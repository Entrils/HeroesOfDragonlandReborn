#if UNITY_EDITOR || DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Items;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // Explicitly installed at runtime; never a NetworkBehaviour or authored scene dependency.
    [DisallowMultipleComponent]
    public sealed class AutomatedMatchSimulation : MonoBehaviour
    {
        private MultiplayerBootstrap bootstrap;
        private DeveloperBotService bots;
        private MatchSimulationOptions options;
        private MatchSimulationDiagnostics diagnostics;
        private MatchSimulationReport report;
        private UnityEngine.Random.State previousRandom;
        private const double TransitionTimeout = 60;
        private double began, roundBegan, nextSample, startupBegan, finishedAt;
        private float playingSeconds;
        private int round = -1, previousBots;
        private bool inRound, recordedFinish, stopping, restarting, disposed, quitOnStop;
        private Task connection;
        public string Status { get; private set; } = "Not started";
        public string ReportPath => report?.DirectoryPath;
        public MatchSimulationCounters Counters => diagnostics?.Total;
        public static AutomatedMatchSimulation Active { get; private set; }
        internal bool FastForward { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FromCommandLine() => HeroesOfDragonland.Multiplayer.MenuSessionRoute.WhenSessionSceneLoaded(InstallInSession);

        private static void InstallInSession()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-hodrSoak") < 0) return;
            var settings = new MatchSimulationOptions();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-hodrSoakMatches") settings.matches = int.Parse(args[i + 1]);
                if (args[i] == "-hodrSoakSeconds") settings.durationSeconds = float.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (args[i] == "-hodrSoakTimeout") settings.matchTimeoutSeconds = float.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (args[i] == "-hodrSoakStuck") settings.stuckSeconds = float.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (args[i] == "-hodrSoakSeed") settings.seed = int.Parse(args[i + 1]);
                if (args[i] == "-hodrSoakOutput") settings.outputDirectory = args[i + 1];
            }
            var simulation = StartRun(settings);
            simulation.quitOnStop = !Application.isEditor;
            simulation.FastForward = !Application.isEditor && Application.isBatchMode && Array.IndexOf(args, "-hodrSoakFast") >= 0;
        }
        public static AutomatedMatchSimulation StartRun(MatchSimulationOptions settings)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Start simulation in Play Mode.");
            settings.Validate();
            if (Active != null) throw new InvalidOperationException("A simulation is already active.");
            var owner = FindAnyObjectByType<MultiplayerBootstrap>();
            if (owner == null || owner.Running || owner.Busy) throw new InvalidOperationException("Simulation requires an idle configured bootstrap.");
            var driver = owner.gameObject.AddComponent<AutomatedMatchSimulation>();
            try { driver.Initialize(owner, settings); return driver; }
            catch { Destroy(driver); throw; }
        }
        private void Initialize(MultiplayerBootstrap owner, MatchSimulationOptions settings)
        {
            bootstrap = owner; options = settings; bots = owner.GetComponent<DeveloperBotService>();
            if (bots == null) throw new InvalidOperationException("Existing developer bots missing.");
            report = new MatchSimulationReport(options.outputDirectory);
            previousRandom = UnityEngine.Random.state; UnityEngine.Random.InitState(options.seed);
            previousBots = bots.RequestedBots;
            diagnostics = new MatchSimulationDiagnostics(owner, Emit);
            began = startupBegan = Time.realtimeSinceStartupAsDouble;
            Active = this; bootstrap.SimulationSpectator = true;
            bots.SetBotCount(6);
            Status = "Starting six-bot local simulation";
            Emit("run-start", JsonUtility.ToJson(settings) + "; loot uses production GUID RNG, not deterministic seed", null);
        }
        private void Update()
        {
            if (disposed || stopping || restarting || diagnostics == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - began >= options.durationSeconds) { _ = StopRun("wall-clock limit"); return; }
            diagnostics.DrainLogs();
            if (diagnostics.Total.exceptions >= 100) { _ = StopRun("error flood; inspect logs"); return; }
            // Start from the normal player loop, after the CLI scene bootstrap has returned.
            if (connection == null) connection = bootstrap.StartSession(GameMode.Single, "m52-soak");
            if (!inRound && now - startupBegan > TransitionTimeout) { _ = StopRun("session/lobby startup timeout: " + bootstrap.Status); return; }
            if (inRound && recordedFinish && now - finishedAt > TransitionTimeout)
            { _ = StopRun("natural reset timeout: " + bootstrap.Status); return; }
            if (bootstrap.Busy) return;
            if (!bootstrap.Running)
            {
                if (connection.IsCompleted) _ = StopRun("session startup/disconnect failure: " + bootstrap.Status);
                return;
            }
            var match = bootstrap.GetComponent<NetworkFortressSpawner>()?.Match;
            if (match == null || match.Object == null || !match.Object.IsValid) return;
            playingSeconds = match.PlayingSeconds;
            if (match.State == MatchPhase.Lobby && bots.SpawnedCount == 6)
            {
                if (inRound)
                {
                    if (!recordedFinish) { _ = StopRun("returned to lobby without a King victory"); return; }
                    string resetError = ValidateReset(match);
                    if (resetError != null) { Emit("reset-invalid", resetError, null); _ = StopRun(resetError); return; }
                    diagnostics.Total.resets++; Emit("reset", "Fresh lobby avatars=" + string.Join(",", bootstrap.Avatars.Select(a => a.Id)), null);
                    inRound = false;
                    if (diagnostics.Total.started >= options.matches) { _ = StopRun("requested matches exhausted"); return; }
                }
                if (!match.CanStartLobby) { Status = "Waiting for balanced six-bot lobby"; return; }
                diagnostics.BeginRound(); round = match.RoundNumber + 1; roundBegan = now; playingSeconds = 0;
                if (FastForward) nextSample = 0;
                inRound = true; recordedFinish = false; startupBegan = now;
                if (!match.TryStartLobby()) { _ = StopRun("lobby start rejected: " + match.PreparationError); return; }
                Emit("round-start", "Six bots; teamA=" + match.TeamACount + " teamB=" + match.TeamBCount, null);
            }
            double sampleTime = FastForward ? playingSeconds : now;
            if (sampleTime >= nextSample)
            {
                nextSample = sampleTime + 1;
                diagnostics.Sample(sampleTime, options.stuckSeconds, match.CanPlay);
                Status = "round=" + match.RoundNumber + " " + match.State + " bots=" + bots.SpawnedCount + " seconds=" + match.PlayingSeconds.ToString("F0");
                if (inRound) foreach (var actor in bootstrap.Avatars)
                {
                    var player = actor.GetComponent<NetworkTestPlayer>();
                    Emit("actor-sample", "hp=" + actor.GetComponent<HeroesOfDragonland.Stats.CharacterStats>().CurrentHealth
                        + " level=" + actor.GetComponent<NetworkSessionProgression>().Level + " chest=" + player.BotBrain?.LastChestResult, player);
                }
                report.Summary(Status, diagnostics.Total, now - began);
            }
            if (inRound && match.MatchEnded && !recordedFinish)
            {
                recordedFinish = true; finishedAt = now; diagnostics.Finished(true);
                foreach (var actor in bootstrap.Avatars)
                {
                    var player = actor.GetComponent<NetworkTestPlayer>();
                    var brain = player.BotBrain;
                    if (brain == null) continue;
                    var kit = brain.Loadout;
                    var plan = kit.Plan;
                    var weapon = actor.GetComponent<Equipment>().EquippedWeapon;
                    Emit("bot-build", $"role={plan.Role} weapon={weapon?.Archetype} purchases={kit.Purchases} sales={kit.Sales} " +
                        $"attributes={plan.Attributes} skills={plan.Skills} adaptations={plan.Adaptations} counters={kit.CounterPurchases} " +
                        $"potions={brain.ConsumablesUsed - brain.TacticsUsed} tactics={brain.TacticsUsed} regroups={brain.Regroups}", player);
                }
                Emit("round-completed", "winner=" + match.Winner + " duration=" + playingSeconds, null);
                WriteRound(match.Winner.ToString());
            }
            if (inRound && !recordedFinish && (FastForward ? playingSeconds : now - roundBegan) >= options.matchTimeoutSeconds)
            {
                recordedFinish = true; diagnostics.Finished(false); Emit("round-timeout", "No natural King victory", null); WriteRound("match timeout");
                _ = RestartAfterFailure();
            }
        }
        private string ValidateReset(NetworkMatch match)
        {
            if (match.PreparationError.ToString().Length != 0) return "round cleanup reported: " + match.PreparationError;
            if (bootstrap.ReservedPlayerCount != 0 || bootstrap.Avatars.Count() != 6 || match.TeamACount != 3 || match.TeamBCount != 3)
                return "round cleanup left an unexpected roster or reservations";
            var runner = bootstrap.Runner;
            foreach (var actor in FindObjectsByType<NetworkObject>(FindObjectsInactive.Include))
            {
                if (!actor.IsValid || actor.Runner != runner) continue;
                if (actor.GetComponent<NetworkEnemy>() != null || actor.GetComponent<NetworkKingObjective>() != null
                    || actor.GetComponent<NetworkFortressGate>() != null || actor.GetComponent<NetworkCamp>() != null
                    || actor.GetComponent<NetworkLootChest>() != null)
                    return "round cleanup left a live world object: " + actor.name;
            }
            return null;
        }
        private void WriteRound(string outcome) => report.Write(new MatchSimulationRecord { kind = "round-summary", round = round,
            message = outcome, playingSeconds = playingSeconds, seconds = Time.realtimeSinceStartupAsDouble - roundBegan, counters = diagnostics.Round });
        private async Task RestartAfterFailure()
        {
            restarting = true;
            await bootstrap.Disconnect();
            if (stopping || disposed) return;
            inRound = false;
            Emit("failed-session-cleanup", "reserved=" + bootstrap.ReservedPlayerCount + " avatars=" + bootstrap.Avatars.Count(), null);
            if (diagnostics.Total.started >= options.matches) { restarting = false; await StopRun("requested attempts exhausted"); return; }
            startupBegan = Time.realtimeSinceStartupAsDouble;
            connection = bootstrap.StartSession(GameMode.Single, "m52-soak");
            await connection; restarting = false;
        }
        public async Task StopRun(string reason = "cancelled")
        {
            if (stopping || disposed) return;
            stopping = true;
            if (inRound && !recordedFinish) { diagnostics.Finished(false); recordedFinish = true; Emit("round-interrupted", reason, null); WriteRound(reason); }
            await bootstrap.Disconnect();
            if (connection != null && !connection.IsCompleted)
            {
                if (await Task.WhenAny(connection, Task.Delay(10000)) != connection) reason += "; startup cancellation did not settle";
            }
            if (disposed) return;
            diagnostics.Sample(Time.realtimeSinceStartupAsDouble, options.stuckSeconds, false);
            Status = "Stopped: " + reason;
            Emit("run-stop", reason + "; avatars=" + bootstrap.Avatars.Count() + " reserved=" + bootstrap.ReservedPlayerCount, null);
            report.Summary(Status, diagnostics.Total, Time.realtimeSinceStartupAsDouble - began);
            bool passed = diagnostics.Total.started == options.matches && diagnostics.Total.completed == options.matches
                && diagnostics.Total.resets == options.matches && diagnostics.Total.exceptions == 0
                && diagnostics.Total.networkErrors == 0 && diagnostics.Total.invalidInventories == 0
                && diagnostics.Total.duplicateLoot == 0 && diagnostics.Total.droppedLogs == 0;
            Dispose();
            Destroy(this);
            if (quitOnStop) Application.Quit(passed ? 0 : 1);
        }
        private void Emit(string kind, string message, NetworkTestPlayer actor)
        {
            var record = new MatchSimulationRecord { kind = kind, message = message, round = round, playingSeconds = playingSeconds,
                seconds = Time.realtimeSinceStartupAsDouble - began, actor = actor != null ? actor.Object.Id.ToString() : null,
                team = actor != null ? actor.Team.ToString() : null, position = actor != null ? actor.transform.position.ToString() : null,
                goal = actor?.BotBrain?.Goal.ToString() };
            if (kind == "actor-sample" && actor != null)
            {
                record.gold = actor.MatchGold;
                var gear = actor.GetComponent<Equipment>();
                for (int i = 1; i <= EquipmentSlots.Count; i++)
                    if (!string.IsNullOrEmpty(gear.GetItemId((EquipmentSlot)i))) record.equippedSlots++;
                var bag = actor.GetComponent<Inventory>();
                for (int i = 0; i < bag.SlotCount; i++)
                {
                    var slot = bag.GetSlot(i);
                    if (!slot.IsEmpty && bag.TryResolveItem(slot.ItemId, out var item))
                        record.bagResale += (long)BaseShop.Resale(item) * slot.Amount;
                }
            }
            report?.Write(record);
        }
        private void Dispose()
        {
            if (disposed) return;
            disposed = true;
            diagnostics?.Dispose(); report?.Dispose();
            if (bootstrap != null) { bootstrap.SimulationSpectator = false; bots.SetBotCount(previousBots); }
            UnityEngine.Random.state = previousRandom;
            if (Active == this) Active = null;
        }
        private void OnDestroy()
        {
            if (!disposed && report != null)
            {
                if (inRound && !recordedFinish) { diagnostics.Finished(false); WriteRound("destroyed/interrupted"); }
                report.Summary("Destroyed/interrupted (shutdown may be pending)", diagnostics.Total, Time.realtimeSinceStartupAsDouble - began);
                Dispose();
            }
        }
    }
}
#endif
