using Fusion;
using HeroesOfDragonland.InventorySystem;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Stats;
using HeroesOfDragonland.Targeting;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.World;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    [DefaultExecutionOrder(100), DisallowMultipleComponent, RequireComponent(typeof(GameplayHudView))]
    public sealed partial class GameplayHudPresenter : MonoBehaviour
    {
        [SerializeField] private MultiplayerBootstrap bootstrap;
        private GameplayHudView view;
        private NetworkObject actor;
        private NetworkTestPlayer localPlayer;
        private CharacterStats stats, targetStats, kingA, kingB;
        private SessionProgression progression;
        private TargetLock targeting;
        private Targetable target;
        private NetworkPlayerRespawn respawn;
        private NetworkMatch match;
        private TeamId localTeam;
        public NetworkObject LocalActor => actor;
        internal bool IsLockedTarget(CharacterStats candidate) => target != null && targetStats == candidate;
        public GameplayHudView View => view;
        private Inventory lootInventory;
        private QuickItemSlots quickItems;
        private HeroesOfDragonland.Skills.SessionSkills sessionSkills;
        private float refreshSkillsAt;
        public QuickItemSelection SelectedQuickItem => quickItems?.Selected ?? default;
        public event System.Action<QuickItemSelection> QuickItemChanged;

        private void BindQuickItems(QuickItemSlots slots)
        {
            if (ReferenceEquals(quickItems, slots)) return;
            if (quickItems != null) quickItems.SelectionChanged -= ShowQuickItem;
            quickItems = slots;
            if (quickItems != null) quickItems.SelectionChanged += ShowQuickItem;
            ShowQuickItem(SelectedQuickItem);
        }

        private void ShowQuickItem(QuickItemSelection selection)
        {
            view.SetQuickItem(selection.SlotCount, selection.Index, selection.Item?.DisplayName, selection.Quantity, selection.Item);
            QuickItemChanged?.Invoke(selection);
        }
        private bool battlefield;
        private (NetworkMatch match, int round, int language)? playingPanel;

        private void Awake()
        {
            view = GetComponent<GameplayHudView>();
            battlefield = gameObject.scene.path == TutorialProgress.BattlefieldPath;
        }
        private void OnEnable()
        {
            if (bootstrap != null) bootstrap.StatusChanged += OnConnectionChanged;
        }
        private void OnDisable()
        {
            if (bootstrap != null) bootstrap.StatusChanged -= OnConnectionChanged;
            BindPlayer(null); BindMatch(null);
        }
        private void OnConnectionChanged(string _) { if (bootstrap == null || !bootstrap.Running) { BindPlayer(null); BindMatch(null); } }
        private void LateUpdate()
        {
            if (bootstrap != null && bootstrap.MenuMatch) view.SetQueueIntro(bootstrap.QueueIntro);
            var runner = bootstrap != null ? bootstrap.Runner : null;
            NetworkObject local = null;
            if (runner != null && runner.IsRunning && runner.LocalPlayer != PlayerRef.None
                && runner.TryGetPlayerObject(runner.LocalPlayer, out var candidate)
                && candidate != null && candidate.IsValid && candidate.HasInputAuthority) local = candidate;
            // Discovery only: lifecycle changes replace avatars and objective IDs. Values use events.
            if (!ReferenceEquals(local, actor)) BindPlayer(local);
            if (actor != null && Time.unscaledTime >= refreshSkillsAt)
            {
                view.SetActiveSkills(sessionSkills);
                view.SetTacticalState(deployables?.RemainingFor(SelectedQuickItem.Item) ?? 0, deployables?.BlindSeconds ?? 0);
                refreshSkillsAt = Time.unscaledTime + .1f;
            }
            var fortress = bootstrap != null ? bootstrap.GetComponent<NetworkFortressSpawner>() : null;
            var current = fortress != null ? fortress.Match : null;
            if (current != null && (current.Object == null || !current.Object.IsValid)) current = null;
            if (!ReferenceEquals(current, match)) BindMatch(current);
            if (match != null)
            {
                BindKing(true, FindStats(match.TeamAKingId));
                BindKing(false, FindStats(match.TeamBKingId));
            }
            RefreshMatch(); // Replicated timers/roster have no change events; read their current snapshot.
            view.Gold?.SetBalance(localPlayer != null && match != null && match.CanPlay ? localPlayer.MatchGold : -1);
            RefreshRespawn();
            RefreshContext();
            RefreshScoreboard(Application.isFocused && PlayerBindings.Held(PlayerControl.Scoreboard));
            if (!ReferenceEquals(target, null) && (target == null || !target.IsValid)) OnTargetChanged(null);
            if (target != null)
            {
                view.PlaceTarget(Camera.main, target.AimPosition);
                bool vulnerable = actor && stats && !stats.IsDead && Combat.FinishingBlow.Vulnerable(targetStats);
                view.SetExecutionHint(vulnerable && actor.TryGetComponent<Combat.MeleeAttack>(out var melee)
                    && melee.InHeavyReach(target.FramingCenter));
            }
        }
        private CharacterStats FindStats(NetworkId id)
            => match.Runner.TryFindObject(id, out var obj) && obj != null ? obj.GetComponent<CharacterStats>() : null;
        private void BindPlayer(NetworkObject value)
        {
            if (lootInventory != null) lootInventory.LootReceived -= view.ShowLoot;
            lootInventory = value != null ? value.GetComponent<Inventory>() : null;
            if (lootInventory != null) lootInventory.LootReceived += view.ShowLoot;
            BindContext(value);
            if (stats != null) { stats.HealthChanged -= view.SetHealth; stats.StaminaChanged -= view.SetStamina; stats.ManaChanged -= view.SetMana; }
            if (progression != null) progression.Changed -= RefreshProgression;
            if (targeting != null) { targeting.TargetChanged -= OnTargetChanged; targeting.AcquisitionFailed -= OnLockFailed; }
            if (respawn != null) { respawn.Died -= RefreshRespawn; respawn.Respawned -= RefreshRespawn; respawn.RespawnCountdownChanged -= OnCountdown; }
            OnTargetChanged(null);
            actor = value; stats = null; progression = null; targeting = null; respawn = null;
            sessionSkills = actor != null ? actor.GetComponent<HeroesOfDragonland.Skills.SessionSkills>() : null;
            view.SetActiveSkills(sessionSkills);
            BindQuickItems(actor != null ? actor.GetComponent<NetworkInventory>()?.QuickSlots : null);
            view.SetTacticalState(0, 0);
            localPlayer = actor != null ? actor.GetComponent<NetworkTestPlayer>() : null;
            localTeam = localPlayer != null ? localPlayer.Team : TeamId.Unassigned;
            view.Gold?.SetBalance(-1);
            view.SetLocal(actor != null);
            if (actor == null) return;
            stats = actor.GetComponent<CharacterStats>();
            progression = actor.GetComponent<SessionProgression>();
            targeting = actor.GetComponent<TargetLock>();
            respawn = actor.GetComponent<NetworkPlayerRespawn>();
            if (stats != null)
            {
                stats.HealthChanged += view.SetHealth; stats.StaminaChanged += view.SetStamina; stats.ManaChanged += view.SetMana;
                view.SetHealth(stats.CurrentHealth, stats.MaxHealth);
                view.SetStamina(stats.CurrentStamina, stats.MaxStamina);
                view.SetMana(stats.CurrentMana, stats.MaxMana);
            }
            if (progression != null) progression.Changed += RefreshProgression;
            RefreshProgression();
            if (targeting != null) { targeting.TargetChanged += OnTargetChanged; targeting.AcquisitionFailed += OnLockFailed; OnTargetChanged(targeting.CurrentTarget); }
            if (respawn != null) { respawn.Died += RefreshRespawn; respawn.Respawned += RefreshRespawn; respawn.RespawnCountdownChanged += OnCountdown; }
            RefreshRespawn();
        }
        private void RefreshProgression()
        {
            if (actor == null || !actor.IsValid) return;
            ObserveLevel(progression != null ? progression.Level : 1);
            view.SetIdentity(L.Tr(TeamName(localTeam)) + "  ·  " + L.Tr("Lvl") + " " + (progression != null ? progression.Level : 1));
            view.SetExperience(progression != null ? progression.CurrentXP : 0, progression != null ? progression.XPRequiredForNextLevel : 0, progression != null && progression.IsMaximumLevel);
        }
        private void OnCountdown(float _) => RefreshRespawn();
        private void RefreshRespawn()
        {
            string text = "";
            if (respawn != null && respawn.Object != null && respawn.Object.IsValid && stats != null && stats.IsDead)
                text = respawn.WaitingForRespawn ? respawn.SecondsUntilRespawn > 0 ? "Respawning in " + Mathf.CeilToInt(respawn.SecondsUntilRespawn) + "s" : "Waiting for a free team spawn point…"
                    : match != null && match.MatchEnded ? "Round over" : "You are down";
            string details = "";
            if (text.Length > 0 && match != null && match.CanPlay)
                details = match.Balance != null && match.Balance.DeathProgressLossPercent > 0 && match.Balance.MaximumDeathExperienceLoss > 0
                    ? "You return at your fortress with your gear and level. Death can cost XP."
                    : "You return at your fortress with your gear and progress.";
            view.SetRespawn(text, details);
            if (respawn != null && respawn.TryGetDeathRecap(out var headline, out var recent, out var assists))
                view.SetDeathRecap(headline, recent, assists);
            else view.SetDeathRecap();
        }
        private void OnTargetChanged(Targetable value)
        {
            if (targetStats != null) targetStats.HealthChanged -= view.SetTargetHealth;
            target = value; targetStats = null;
            // Only the local lock's explicitly selected, same-session target exposes health.
            var networkTarget = value != null ? value.GetComponentInParent<NetworkObject>() : null;
            if (actor == null || networkTarget == null || !networkTarget.IsValid || networkTarget.Runner != actor.Runner) target = null;
            view.SetTarget(target != null);
            if (target == null) return;
            view.SetTargetName(networkTarget.name.Replace("(Clone)", "").Trim());
            targetStats = target.GetComponentInParent<CharacterStats>();
            if (targetStats != null) { targetStats.HealthChanged += view.SetTargetHealth; view.SetTargetHealth(targetStats.CurrentHealth, targetStats.MaxHealth); }
            else view.SetTargetHealth(0, 0);
        }
        private void BindMatch(NetworkMatch value)
        {
            if (match != null) { match.StateChanged -= OnPhase; match.Ended -= OnEnded; }
            BindKing(true, null); BindKing(false, null);
            match = value;
            ResetContext();
            if (match != null) { match.StateChanged += OnPhase; match.Ended += OnEnded; }
            RefreshMatch();
        }
        private void OnPhase(MatchPhase _) { RefreshMatch(); RefreshRespawn(); }
        private void OnEnded(TeamId _) => RefreshMatch();
        private void BindKing(bool isA, CharacterStats value)
        {
            var previous = isA ? kingA : kingB;
            if (ReferenceEquals(previous, value)) return;
            if (previous != null) { if (isA) previous.HealthChanged -= OnKingA; else previous.HealthChanged -= OnKingB; }
            if (isA) kingA = value; else kingB = value;
            SetKingBaseline(isA, value != null && value.MaxHealth > 0 ? value.CurrentHealth : -1);
            if (value != null) { if (isA) value.HealthChanged += OnKingA; else value.HealthChanged += OnKingB; }
            view.SetKing(isA, value != null ? value.CurrentHealth : 0, value != null ? value.MaxHealth : 0);
        }
        private void OnKingA(float hp, float max) { view.SetKing(true, hp, max); ObserveKing(true, hp, max); }
        private void OnKingB(float hp, float max) { view.SetKing(false, hp, max); ObserveKing(false, hp, max); }
        private static string TeamName(TeamId team) => team == TeamId.TeamA ? "Team A" : team == TeamId.TeamB ? "Team B" : "Unassigned";
        private void RefreshMatch()
        {
            bool valid = match != null && match.Object != null && match.Object.IsValid;
            view.SetClock(valid && match.State == MatchPhase.Playing ? Mathf.FloorToInt(match.PlayingSeconds) : -1);
            if (battlefield)
            {
                var weather = BattlefieldWeather.ForMatch(match);
                string sky = weather.Rain > .08f ? L.Tr("Rain") : weather.Mist > .25f ? L.Tr("Mist")
                    : weather.Cloud > .55f ? L.Tr("Overcast") : L.Tr("Clear skies");
                view.SetWeather(weather.Active ? Mathf.FloorToInt(weather.Hour * 60) : -1, sky, weather.Daylight);
            }
            // The clock and weather run independently of the stable Playing objective.
            if (valid && match.State == MatchPhase.Playing && match.PreparationError.Length == 0)
            {
                var current = (match, match.RoundNumber, L.Current);
                if (playingPanel == current) return;
                playingPanel = current;
            }
            else playingPanel = null;
            view.SetMatchPanelVisible(valid && match.State != MatchPhase.Lobby);
            view.SetObjectives(valid && (match.State == MatchPhase.Playing || match.State == MatchPhase.Starting));
            if (!valid)
            { view.SetMatch("Not connected", "Join a match to see objectives.", ""); return; }
            string state = L.Tr("Round") + " " + match.RoundNumber + " · " + match.State;
            string goal = "Kill the enemy King.";
            if (match.State == MatchPhase.Playing) state = L.Tr("Round") + " " + match.RoundNumber;
            if (match.State == MatchPhase.Lobby) { state = "Lobby · " + (match.TeamACount + match.TeamBCount) + " / " + match.RequiredPlayers; goal = "Ready up. The host starts when both teams are ready."; }
            if (match.State == MatchPhase.Starting) state = match.SecondsRemaining > 0 ? "Starting in " + Mathf.CeilToInt(match.SecondsRemaining) + "s" : "Waiting for team spawn points…";
            if (match.State == MatchPhase.Finished) goal = bootstrap.MenuMatch ? L.Tr("Match results") :
                "Returning to lobby in " + Mathf.CeilToInt(match.SecondsRemaining) + "s";
            if (match.State == MatchPhase.ReturningToLobby) goal = "Resetting round…";
            if (match.PreparationError.Length > 0) goal = match.PreparationError.ToString();
            string outcome = "";
            if (match.MatchEnded)
            {
                // Phase callbacks can run after despawn, before LateUpdate rebinds the avatar.
                outcome = localTeam != TeamId.Unassigned ? (localTeam == match.Winner ? L.Tr("Victory") : L.Tr("Defeat")).ToUpperInvariant() + " · " + TeamName(match.Winner) : TeamName(match.Winner) + " wins";
            }
            view.SetMatch(state, goal, outcome, match.State == MatchPhase.Finished
                || match.State == MatchPhase.ReturningToLobby || match.PreparationError.Length > 0);
        }
    }
}
