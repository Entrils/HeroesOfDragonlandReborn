#if UNITY_EDITOR || DEBUG
using System;
using System.IO;
using System.Text.RegularExpressions;
using Fusion;
using HeroesOfDragonland.EquipmentSystem;
using HeroesOfDragonland.Items;
using HeroesOfDragonland.Match;
using HeroesOfDragonland.Multiplayer;
using HeroesOfDragonland.Player;
using HeroesOfDragonland.Teams;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeroesOfDragonland.Development
{
    public enum FeedbackCategory { Bug, BalanceIssue, UxProblem, NetworkProblem, VisualProblem, Other }

    [Serializable]
    public sealed class FeedbackContext
    {
        public string gameVersion, scene, matchState, connectionState, localTeam, equippedWeapon, equippedWeaponId;
        public int pingMilliseconds = -1;
        public bool hasPosition;
        public Vector3 position;

        internal static FeedbackContext Capture(MultiplayerBootstrap bootstrap, PlayerController offlinePlayer)
        {
            var context = new FeedbackContext
            {
                gameVersion = Application.version,
                scene = SceneManager.GetActiveScene().name,
                connectionState = bootstrap != null ? bootstrap.ConnectionState.ToString() : nameof(NetworkConnectionState.Offline),
                matchState = "No match",
                localTeam = nameof(TeamId.Unassigned),
                equippedWeapon = "Unavailable"
            };
            if (bootstrap == null && UnityEngine.Object.FindAnyObjectByType<MatchManager>() is { } offlineMatch)
                context.matchState = offlineMatch.State.ToString();

            GameObject actor = offlinePlayer != null ? offlinePlayer.gameObject : null;
            var runner = bootstrap != null ? bootstrap.Runner : null;
            if (runner != null && runner.IsRunning)
            {
                var match = bootstrap.GetComponent<NetworkFortressSpawner>()?.Match;
                if (match != null && match.Object != null && match.Object.IsValid)
                    context.matchState = match.State.ToString();
                if (runner.IsServer && runner.LocalPlayer != PlayerRef.None) context.pingMilliseconds = 0;
                else if (!runner.IsServer)
                {
                    double milliseconds = runner.GetPlayerRtt(PlayerRef.None) * 1000;
                    if (double.IsFinite(milliseconds) && milliseconds > 0 && milliseconds <= int.MaxValue)
                        context.pingMilliseconds = Mathf.Max(1, (int)Math.Round(milliseconds));
                }
                if (runner.LocalPlayer != PlayerRef.None && runner.TryGetPlayerObject(runner.LocalPlayer, out var avatar)
                    && avatar != null && avatar.IsValid && avatar.HasInputAuthority)
                {
                    actor = avatar.gameObject;
                    if (actor.TryGetComponent<NetworkTestPlayer>(out var player)) context.localTeam = player.Team.ToString();
                }
            }
            if (actor == null) return context;

            if (offlinePlayer != null) context.localTeam = (TeamIdentity.Find(actor)?.Team ?? TeamId.Unassigned).ToString();
            var point = actor.transform.position;
            context.hasPosition = float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);
            if (context.hasPosition) context.position = point;
            var item = actor.GetComponent<Equipment>()?.GetItem(EquipmentSlot.MainHand);
            if (item != null && item.Weapon != null)
            {
                context.equippedWeapon = item.DisplayName;
                context.equippedWeaponId = item.Id;
            }
            else context.equippedWeapon = "Unarmed";
            return context;
        }
    }

    [Serializable]
    public sealed class FeedbackDiagnostic
    {
        public string area, severity, code;
        public int secondsBeforeOpening, occurrences;
    }

    [Serializable]
    public sealed class FeedbackReport
    {
        public int schemaVersion = 1;
        public string category, details;
        public FeedbackContext context;
        public FeedbackDiagnostic[] recentDiagnostics;
    }

    public interface IFeedbackSink
    {
        void Store(FeedbackReport report);
    }

    public sealed class LocalFeedbackSink : IFeedbackSink
    {
        public static string DefaultDirectory => Path.Combine(Application.persistentDataPath, "AlphaFeedback");
        private readonly string directory;

        public LocalFeedbackSink(string directory) => this.directory = directory;

        public void Store(FeedbackReport report)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "feedback-" + Guid.NewGuid().ToString("N") + ".json");
            string temporary = path + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(report, true));
                File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }

    internal sealed class FeedbackSubmission
    {
        internal const int MaximumDetailsLength = 1600;
        private readonly IFeedbackSink sink;

        // Tester text is optional. Reject common contact details, account identifiers and secret formats.
        // Keep the text in the editor field so the tester can revise it, and never echo it to the Console.
        private static readonly Regex SensitiveText = new(
            @"\b[\w.%+\-]+@[\w.\-]+\.[a-z]{2,}\b|\b(?:password|passwd|passphrase|pwd|secret|api[ _-]?key|access[ _-]?token|session[ _-]?token|account[ _-]?(?:id|number|name)|email|username|phone|room[ _-]?code|invite[ _-]?code)\b\s*(?:[:=]|is\b)\s*\S"
            + @"|\bBearer\s+\S+|\beyJ[\w-]+\.[\w-]+\.[\w-]+\b|\b(?:sk-[\w-]{12,}|gh[pousr]_[a-z0-9]{12,}|github_pat_[\w]{12,}|AKIA[A-Z0-9]{16})\b|-----BEGIN [A-Z ]*PRIVATE KEY-----"
            + @"|\b(?:\d{1,3}\.){3}\d{1,3}\b|\b(?:\d[ -]?){13,19}\b|\b\d{3}[- .]\d{3}[- .]\d{4}\b|\b[a-z]:[\\/](?:users|documents and settings)[\\/]|/(?:home|Users)/[^/\s]+/|\bhttps?://\S*@",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal FeedbackSubmission(IFeedbackSink sink) => this.sink = sink;

        internal bool TrySubmit(FeedbackCategory category, string details, FeedbackContext context,
            FeedbackDiagnostic[] diagnostics, out string message)
        {
            details = details?.Trim() ?? "";
            if (details.Length > MaximumDetailsLength || SensitiveText.IsMatch(details))
            {
                message = details.Length > MaximumDetailsLength
                    ? $"Keep details within {MaximumDetailsLength} characters."
                    : "Remove the account, contact, or credential details before saving.";
                return false;
            }
            if (!Enum.IsDefined(typeof(FeedbackCategory), category) || context == null)
            {
                message = "Choose a feedback category and reopen the form if needed.";
                return false;
            }
            try
            {
                sink.Store(new FeedbackReport
                {
                    category = category.ToString(), details = details, context = context,
                    recentDiagnostics = diagnostics ?? Array.Empty<FeedbackDiagnostic>()
                });
                message = "Feedback saved locally.";
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[AlphaFeedback] Report export failed (" + exception.GetType().Name + ").");
                message = "Feedback could not be saved. Try again.";
                return false;
            }
        }
    }
}
#endif
