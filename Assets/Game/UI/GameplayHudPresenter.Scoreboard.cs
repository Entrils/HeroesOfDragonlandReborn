using System.Collections.Generic;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Progression;
using HeroesOfDragonland.Teams;
using HeroesOfDragonland.UI.Minimap;
using HeroesOfDragonland.World;
using UnityEngine;

namespace HeroesOfDragonland.UI
{
    public sealed partial class GameplayHudPresenter
    {
        private readonly List<TacticalMapSubject> scorePlayers = new(NetworkTeamRoster.PlayerCapacity);
        private readonly ScoreboardEntry[] scoreEntries = new ScoreboardEntry[NetworkTeamRoster.PlayerCapacity];
        private float refreshBoardAt;

        internal void RefreshScoreboard(bool held)
        {
            var board = view.Scoreboard;
            if (board == null) return;
            if (!held || !view.isActiveAndEnabled || actor == null || !actor.IsValid || !actor.HasInputAuthority
                || match == null || !match.CanPlay || (inputGate != null && inputGate.IsBlocked
                    && (stats == null || !stats.IsDead || inputGate.HasBlockOtherThan<BattlefieldCamera>())))
            {
                view.HideScoreboard();
                return;
            }
            if (board.Visible && Time.unscaledTime < refreshBoardAt) return;
            refreshBoardAt = Time.unscaledTime + .2f;
            scorePlayers.Clear();
            foreach (var subject in TacticalMapSubject.Active)
            {
                if (!subject || !subject.Valid || !subject.Player || subject.Actor.Runner != actor.Runner
                    || subject.Player.Team is not (TeamId.TeamA or TeamId.TeamB)) continue;
                scorePlayers.Add(subject);
            }
            scorePlayers.Sort((a, b) => a.Player.ParticipantNumber.CompareTo(b.Player.ParticipantNumber));
            int count = Mathf.Min(scorePlayers.Count, scoreEntries.Length);
            for (int i = 0; i < count; i++)
            {
                var subject = scorePlayers[i];
                var player = subject.Player;
                var entry = scoreEntries[i] ??= new ScoreboardEntry();
                entry.Team = player.Team;
                entry.Local = subject.Actor == actor;
                entry.Disconnected = player.IsSuspended;
                entry.Dead = subject.Stats != null && subject.Stats.Dead;
                string nickname = player.ScoreName.ToString();
                entry.Name = player.IsBot ? L.Tr("Bot") + " " + player.ParticipantNumber
                    : string.IsNullOrWhiteSpace(nickname) || nickname == "Player"
                        ? L.Tr("Player") + " " + player.ParticipantNumber : nickname;
                // SessionProgression applies the replicated level and XP together on clients.
                var session = player.GetComponent<SessionProgression>();
                entry.Level = session != null ? session.Level : 1;
                entry.LevelProgress = session != null
                    ? ScoreboardRules.LevelFraction(session.CurrentXP, session.XPRequiredForNextLevel, session.IsMaximumLevel)
                    : 0f;
                entry.Kills = player.ScoreKills;
                entry.Deaths = player.ScoreDeaths;
                entry.Assists = player.ScoreAssists;
                entry.Gold = player.MatchGold;
                entry.Ping = player.IsBot || player.IsSuspended ? -1 : player.PingMilliseconds;
                var equipment = player.GetComponent<Equipment>();
                for (int slot = 0; slot < EquipmentSlots.Count; slot++)
                    entry.Gear[slot] = equipment != null ? equipment.GetItem((EquipmentSlot)(slot + 1)) : null;
            }
            view.ShowScoreboard(scoreEntries, count, (int)match.PlayingSeconds);
        }
    }
}
