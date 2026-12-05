#if UNITY_EDITOR || DEBUG
using System;
using System.Collections.Generic;
using HeroesOfDragonland.Multiplayer;
using UnityEngine;

namespace HeroesOfDragonland.Development
{
    // Store only projections of known log patterns. Raw log text and stack traces never enter the buffer.
    internal sealed class FeedbackLogBuffer
    {
        private const int Capacity = 24;
        private const double WindowSeconds = 120;
        private const string NetworkPrefix = "[NetworkState] ";
        private const string MatchPrefix = "[MatchLifecycle] round=";
        private readonly List<Entry> entries = new(Capacity);

        private struct Entry
        {
            internal string Area, Severity, Code;
            internal double At;
            internal int Occurrences;
        }

        internal void Receive(string message, string stack, LogType type)
        {
            if (!TryProject(message, type, out string area, out string code)) return;
            double now = Time.realtimeSinceStartupAsDouble;
            string severity = type.ToString();
            if (entries.Count > 0)
            {
                var previous = entries[^1];
                if (previous.Area == area && previous.Code == code && previous.Severity == severity && now - previous.At <= 2)
                {
                    previous.At = now;
                    previous.Occurrences++;
                    entries[^1] = previous;
                    return;
                }
            }
            if (entries.Count == Capacity) entries.RemoveAt(0);
            entries.Add(new Entry { Area = area, Severity = severity, Code = code, At = now, Occurrences = 1 });
        }

        internal FeedbackDiagnostic[] Snapshot()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            var recent = new List<FeedbackDiagnostic>(entries.Count);
            foreach (var entry in entries)
                if (now - entry.At <= WindowSeconds)
                    recent.Add(new FeedbackDiagnostic
                    {
                        area = entry.Area, severity = entry.Severity, code = entry.Code,
                        secondsBeforeOpening = (int)Math.Max(0, now - entry.At), occurrences = entry.Occurrences
                    });
            return recent.ToArray();
        }

        private static bool TryProject(string message, LogType type, out string area, out string code)
        {
            area = code = null;
            if (string.IsNullOrEmpty(message) || message.StartsWith("[AlphaFeedback]", StringComparison.Ordinal)) return false;
            if (message.StartsWith(NetworkPrefix, StringComparison.Ordinal))
            {
                int end = message.IndexOf(':', NetworkPrefix.Length);
                int length = end - NetworkPrefix.Length;
                if (length <= 0 || length > 32 || !Enum.TryParse(message.Substring(NetworkPrefix.Length, length), out NetworkConnectionState state)
                    || !Enum.IsDefined(typeof(NetworkConnectionState), state)) return false;
                area = "Network"; code = state.ToString();
            }
            else if (message.StartsWith(MatchPrefix, StringComparison.Ordinal))
            {
                int start = message.IndexOf(" state=", MatchPrefix.Length, StringComparison.Ordinal);
                if (start < 0 || message.Length - start > 32 || !Enum.TryParse(message.Substring(start + 7), out MatchPhase phase)
                    || !Enum.IsDefined(typeof(MatchPhase), phase)) return false;
                area = "Match"; code = phase.ToString();
            }
            else if (message.StartsWith("Camp initialization failed:", StringComparison.Ordinal))
            { area = "World"; code = "Camp initialization failed"; }
            else if (message.StartsWith("Camp chest spawn will retry:", StringComparison.Ordinal))
            { area = "World"; code = "Camp chest spawn retry"; }
            else if (message.StartsWith("[Fusion]", StringComparison.Ordinal) && type is LogType.Warning or LogType.Error or LogType.Exception)
            { area = "Network"; code = "Fusion diagnostic"; }
            else if (type is LogType.Error or LogType.Assert or LogType.Exception)
            {
                area = "Runtime";
                code = message.StartsWith("NullReferenceException:", StringComparison.Ordinal) ? "NullReferenceException"
                    : message.StartsWith("InvalidOperationException:", StringComparison.Ordinal) ? "InvalidOperationException"
                    : message.StartsWith("MissingReferenceException:", StringComparison.Ordinal) ? "MissingReferenceException"
                    : type == LogType.Exception ? "Other exception" : type == LogType.Assert ? "Assertion" : "Error";
            }
            return code != null;
        }
    }
}
#endif
