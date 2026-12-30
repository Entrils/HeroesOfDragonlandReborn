using System.Collections.Generic;
using Fusion;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.UI.Minimap;
using HeroesOfDragonland.World.Camps;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    public sealed partial class GameplayHudPresenter
    {
        private readonly Dictionary<NetworkId, int> campCompletions = new();
        private NetworkChestInteractor chest;
        private NetworkLootChest readyChest;
        private long rejectedRevision;
        private NetworkInventory deployables;
        private LocalGameplayInputGate inputGate;
        private int lastLevel, contextRound = -1;
        private int towerHealth = -1;
        private float nextTowerAlert;
        private float kingAHealth = -1, kingBHealth = -1, kingWarningUntil, nextCampCheck, feedbackUntil;
        private bool lowStamina, feedbackWarning;
        private string contextMessage = "";
        private enum Notice { None, Hint, ChestReady, Progress, Warning, ChestWarning }
        private Notice priority;
        private string deferredProgress;

        private void BindContext(NetworkObject value)
        {
            if (chest != null) chest.InteractionResolved -= OnChest;
            chest = value != null ? value.GetComponent<NetworkChestInteractor>() : null;
            if (chest != null) chest.InteractionResolved += OnChest;
            if (deployables != null) deployables.DeployableResolved -= OnInteraction;
            deployables = value != null ? value.GetComponent<NetworkInventory>() : null;
            if (deployables != null) deployables.DeployableResolved += OnInteraction;
            inputGate = bootstrap != null ? bootstrap.GetComponent<LocalGameplayInputGate>() : null;
            lastLevel = 0;
            lowStamina = false;
            ResetContext();
        }

        private void ResetContext()
        {
            view.ClearLoot();
            lastBlessing = -1;
            readyChest = null;
            contextRound = -1;
            towerHealth = -1;
            nextTowerAlert = 0;
            campCompletions.Clear();
            nextCampCheck = kingWarningUntil = feedbackUntil = 0;
            priority = Notice.None;
            contextMessage = "";
            deferredProgress = null;
        }

        private void ObserveLevel(int level)
        {
            if (lastLevel > 0 && level > lastLevel)
                ShowNotice("Level " + level + " · Skills [" + PlayerBindings.Hint(PlayerControl.Skills) + "]", Notice.Progress, 4);
            lastLevel = level;
        }

        internal void SkillBlocked(string reason) => ShowNotice(L.Tr(reason), Notice.Hint, 1.4f);
        private void OnLockFailed() => ShowNotice("No target in view", Notice.Hint, 2.5f);
        private void OnInteraction(bool accepted, string message) => ShowNotice(L.Tr(message), accepted ? Notice.Progress : Notice.Warning, 4);
        private void OnChest(bool accepted, string message)
        {
            if (!accepted && lootInventory != null) rejectedRevision = lootInventory.Revision;
            if (priority is Notice.ChestReady or Notice.ChestWarning) feedbackUntil = 0;
            ShowNotice(message, accepted ? Notice.Hint : Notice.ChestWarning, accepted ? 2 : 4);
        }

        private void ShowNotice(string message, Notice importance, float duration)
        {
            if (match == null || !match.CanPlay || string.IsNullOrEmpty(message)) return;
            float now = Time.unscaledTime;
            if (now < feedbackUntil)
            {
                if (message == contextMessage) return;
                if (importance == Notice.Progress && priority >= Notice.Progress)
                {
                    deferredProgress = message;
                    return;
                }
                if (importance < priority) return;
                if (priority == Notice.Progress && importance >= Notice.Warning) deferredProgress = contextMessage;
            }
            contextMessage = message;
            feedbackWarning = importance >= Notice.Warning;
            priority = importance;
            feedbackUntil = now + duration;
        }

        private void SetKingBaseline(bool isA, float hp)
        {
            if (isA) kingAHealth = hp;
            else kingBHealth = hp;
        }

        private void ObserveKing(bool isA, float hp, float max)
        {
            float previous = isA ? kingAHealth : kingBHealth;
            SetKingBaseline(isA, max > 0 ? hp : -1);
            if (localTeam == (isA ? TeamId.TeamA : TeamId.TeamB) && match != null && match.CanPlay
                && max > 0 && previous >= 0 && hp > 0 && hp < previous)
                kingWarningUntil = Time.unscaledTime + 6;
        }

        private void RefreshContext()
        {
            bool playing = actor != null && actor.IsValid && stats != null && match != null && match.CanPlay;
            bool alive = playing && !stats.IsDead;
            float now = Time.unscaledTime;
            if (playing && contextRound != match.RoundNumber)
            {
                ResetContext();
                contextRound = match.RoundNumber;
            }
            if (playing && now >= nextCampCheck)
            {
                nextCampCheck = now + .15f;
                ObserveCamps(alive);
                if (match.TowerFor(localTeam) is { } tower)
                {
                    if (alive && tower.Health < towerHealth)
                    {
                        if (!tower.IsAlive) ShowNotice(L.Tr("Your watchtower is down."), Notice.Warning, 5);
                        else if (now >= nextTowerAlert)
                        {
                            ShowNotice(L.Tr("Your watchtower is under attack!"), Notice.Warning, 3);
                            nextTowerAlert = now + 12;
                        }
                    }
                    towerHealth = tower.Health;
                }
            }
            if (!alive) deferredProgress = null;
            if (priority == Notice.ChestWarning && lootInventory != null && lootInventory.Revision != rejectedRevision)
                feedbackUntil = 0;
            if (priority == Notice.ChestReady && (readyChest == null || readyChest.Object == null
                || !readyChest.Object.IsValid || !readyChest.AvailableTo(actor))) feedbackUntil = 0;
            if (alive && now >= feedbackUntil && deferredProgress != null)
            {
                string message = deferredProgress;
                deferredProgress = null;
                ShowNotice(message, Notice.Progress, 3);
            }
            lowStamina = alive && stats.MaxStamina > 0
                && stats.CurrentStamina / stats.MaxStamina <= (lowStamina ? .32f : .22f);
            view.SetStaminaWarning(lowStamina);
            view.SetKingWarning(playing && now < kingWarningUntil);
            UpdateWarden(playing);
            bool showContext = alive && (inputGate == null || !inputGate.IsBlocked);
            string prompt = showContext && chest != null ? chest.Prompt : "";
            if (showContext && localPlayer != null && match.Balance != null)
            {
                if (localPlayer.AtBaseShop)
                {
                    if (string.IsNullOrEmpty(prompt)) prompt = L.Tr("Base shop") + "  [" + PlayerBindings.Hint(PlayerControl.Shop) + "]";
                }
                else if (Application.isFocused && PlayerBindings.Pressed(PlayerControl.Shop))
                    ShowNotice(L.Tr("Return to your spawn area to trade."), Notice.Hint, 2);
            }
            if (showContext && string.IsNullOrEmpty(prompt) && BattlefieldSight.InBrush(actor.gameObject.scene, actor.transform.position))
                prompt = L.Tr("In brush · Wards and nearby enemies can see you");
            view.SetContext(showContext && now < feedbackUntil ? contextMessage : "", prompt, feedbackWarning);
        }

        private int lastBlessing = -1;
        private TeamId lastVictor;
        private bool announcing, wardenAlive;

        private void UpdateWarden(bool playing)
        {
            int seconds = playing ? Mathf.CeilToInt(match.BlessingLeft(match.WardenVictor)) : 0;
            bool announcement = playing && match.WardenAnnouncement;
            bool active = playing && match.WardenAlive;
            var winner = playing ? match.WardenVictor : TeamId.Unassigned;
            if (lastBlessing == seconds && lastVictor == winner && announcing == announcement && wardenAlive == active) return;
            lastBlessing = seconds;
            lastVictor = winner;
            announcing = announcement;
            wardenAlive = active;
            bool hostile = winner != TeamId.Unassigned && winner != localTeam;
            string text = announcement ? active ? L.Tr("The Stone Warden has awakened")
                : L.Tr("Stone Warden defeated") : "";
            if (seconds > 0)
            {
                if (text.Length > 0) text += "\n";
                text += hostile ? L.Format("Enemy damage +15% · {0}s", seconds)
                    : L.Format("Team damage +15% · {0}s", seconds);
            }
            view.SetWarden(text, hostile);
        }

        private void ObserveCamps(bool alive)
        {
            foreach (var subject in TacticalMapSubject.Active)
            {
                if (subject == null || !subject.Valid || subject.Camp == null || subject.Actor.Runner != actor.Runner) continue;
                var camp = subject.Camp;
                int count = camp.CompletionCount;
                bool newlyCleared = campCompletions.TryGetValue(subject.Actor.Id, out int previous) && count > previous;
                if (!newlyCleared || !alive || camp.State != NetworkCampState.Cleared
                    || (actor.transform.position - camp.transform.position).sqrMagnitude > 18 * 18)
                {
                    campCompletions[subject.Actor.Id] = count;
                    continue;
                }
                // The camp snapshot may arrive before the reward object.
                if (camp.ChestId == default || !actor.Runner.TryFindObject(camp.ChestId, out var reward)
                    || reward == null || !reward.TryGetComponent<NetworkLootChest>(out var available)) continue;
                campCompletions[subject.Actor.Id] = count;
                if (!available.AvailableTo(actor)) continue;
                readyChest = available;
                ShowNotice(camp.Definition?.Difficulty == CampDifficulty.Contested
                    ? L.Tr("Boss defeated · Chest ready")
                    : L.Tr("Camp cleared · Chest ready"), Notice.ChestReady, 4);
            }
        }
    }
}
