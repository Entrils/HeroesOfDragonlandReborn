#if UNITY_EDITOR || DEBUG
using System;
using UnityEngine;

namespace HeroesOfDragonland.Multiplayer
{
    // Opt-in six-process fixture. Never auto-accept on the regular public queues.
    internal static class MenuQueueProbe
    {
        internal static OnlineSessionKind? Selection { get; private set; }
        internal static bool Stall { get; private set; }
        internal static bool SkipReady { get; private set; }
        internal static bool Decline { get; private set; }
        private static bool readyTest;
        private static double confirming;
        private static bool timeout, found, done;
        private static double loading, freeze;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Configure()
        {
            Selection = null;
            Stall = found = done = false;
            loading = freeze = confirming = 0;
            SkipReady = Decline = readyTest = false;
            if (!Application.isBatchMode) return;
            var args = Environment.GetCommandLineArgs();
            int mode = Array.IndexOf(args, "-hodrMenuQueue");
            int group = Array.IndexOf(args, "-hodrQuickQueue");
            if (mode < 0 || mode + 1 >= args.Length || group < 0 || group + 1 >= args.Length ||
                !Guid.TryParse(args[group + 1], out _)) return;
            Selection = args[mode + 1] == "ranked" ? OnlineSessionKind.Ranked : OnlineSessionKind.QuickPlay;
            timeout = Array.IndexOf(args, "-hodrQueueTimeout") >= 0;
            Stall = timeout && Array.IndexOf(args, "-hodrQueueStall") >= 0;
            readyTest = Array.IndexOf(args, "-hodrReadyTest") >= 0;
            SkipReady = readyTest && Array.IndexOf(args, "-hodrSkipReady") >= 0;
            Decline = SkipReady && Array.IndexOf(args, "-hodrDecline") >= 0;
        }

        internal static void Exit(bool missed, bool cancelled)
        {
            if (SkipReady && !done) Finish(confirming > 0 && (Decline ? cancelled :
                missed && Time.realtimeSinceStartupAsDouble - confirming >= 18), "left");
        }

        internal static void Observe(OnlineSessionKind kind, QueueSnapshot state, NetworkMatch match)
        {
            if (done) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (kind != Selection) { Finish(false, "wrong queue"); return; }
            if (!found)
            {
                found = true;
                Debug.Log("[MenuQueue] Searching " + kind);
            }
            if (!state.Loading)
            {
                if (readyTest && state.Confirming && confirming == 0) confirming = now;
                if (readyTest && !SkipReady && confirming > 0 && !state.Confirming)
                    Finish(MenuSessionRoute.AtMenu && state.accepted == 0 && state.members.Length == 5, "searching");
                if (loading > 0) Finish(timeout && MenuSessionRoute.AtMenu && now - loading >= 115, "requeued");
                return;
            }
            if (readyTest) { Finish(false, "loaded without all confirmations"); return; }
            if (loading == 0)
            {
                loading = now;
                Debug.Log("[MenuQueue] Six accepted");
            }
            if (match == null || match.Object == null || !match.Object.IsValid) return;
            if (match.State == MatchPhase.Starting)
            {
                if (timeout || !state.Complete || match.CanPlay) { Finish(false, "early start"); return; }
                if (freeze == 0)
                {
                    freeze = now;
                    Debug.Log("[MenuQueue] Freeze " + match.SecondsRemaining);
                    if (match.SecondsRemaining < 25 || match.SecondsRemaining > 30.5f) Finish(false, "duration");
                }
            }
            if (match.State == MatchPhase.Playing)
                Finish(!timeout && freeze > 0 && now - freeze >= 24 && match.TeamACount == 3 &&
                    match.TeamBCount == 3 && match.CanPlay, "playing");
        }

        private static void Finish(bool pass, string detail)
        {
            done = true;
            Debug.Log("[MenuQueue] " + (pass ? "PASS " : "FAIL ") + detail);
        }
    }
}
#endif
