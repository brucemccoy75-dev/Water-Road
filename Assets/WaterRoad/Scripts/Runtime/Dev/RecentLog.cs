using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad
{
    /// <summary>
    /// The last minute of this process's log, client and server alike, so a bug report can carry the lines
    /// that led up to it (BugReports, GameServer.Report). Warnings and errors keep their first stack lines.
    /// </summary>
    public static class RecentLog
    {
        const float KeepSeconds = 60f;
        const int MaxLines = 1500, MaxChars = 600;

        static readonly Queue<(DateTime at, string text)> lines = new Queue<(DateTime, string)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            lock (lines) lines.Clear();
            Application.logMessageReceivedThreaded -= OnLog;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            string text = type == LogType.Log ? message : $"{type.ToString().ToUpperInvariant()} {message}";
            if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) && !string.IsNullOrEmpty(stack))
                text += "\n    " + string.Join("\n    ", stack.Trim().Split('\n'), 0, Mathf.Min(5, stack.Trim().Split('\n').Length));
            Add(text);
        }

        /// <summary>A line of our own that is not in Unity's log (the client adds what the chat box showed).</summary>
        public static void Add(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (text.Length > MaxChars) text = text.Substring(0, MaxChars) + "...";
            DateTime now = DateTime.Now;
            lock (lines)
            {
                lines.Enqueue((now, text));
                while (lines.Count > MaxLines || (now - lines.Peek().at).TotalSeconds > KeepSeconds) lines.Dequeue();
            }
        }

        /// <summary>The lines of the last this many seconds, oldest first, each with its clock time.</summary>
        public static string Last(float seconds)
        {
            DateTime from = DateTime.Now.AddSeconds(-seconds);
            var sb = new System.Text.StringBuilder();
            lock (lines)
                foreach (var (at, text) in lines)
                    if (at >= from) sb.Append(at.ToString("HH:mm:ss.fff ")).Append(text).Append('\n');
            return sb.ToString();
        }
    }
}
