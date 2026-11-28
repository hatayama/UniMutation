using System;
using System.Linq;
using UnityEngine;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// The one line the Editor logs when it stops a run or a dry run. The launcher finds the line in the Editor's log by
    /// its prefix and shows the reason after it, in the terminal and in the window.
    /// </summary>
    internal static class FatalLog
    {
        /// <summary>
        /// The start of the line. The launcher looks for the same text (EditorLog.FatalPrefix), so both change together.
        /// </summary>
        public const string Prefix = "[UniMutation] fatal: ";

        /// <summary>
        /// Logs <paramref name="reason"/> as an error on the fatal line.
        /// </summary>
        public static void Write(string reason)
        {
            Debug.LogError(Line(reason));
        }

        /// <summary>
        /// The fatal line for <paramref name="reason"/>, with the reason's lines joined by spaces: the launcher reads only
        /// that line, because Unity writes a stack trace after it.
        /// </summary>
        public static string Line(string reason)
        {
            string[] parts = reason
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Trim())
                .Where(part => part.Length > 0)
                .ToArray();
            return Prefix + string.Join(" ", parts);
        }
    }
}
