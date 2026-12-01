using System;
using System.IO;
using UnityEngine;

namespace UniMutation.Editor.Window
{
    /// <summary>
    /// How the last run ended, from the file the launcher writes when a run ends.
    /// </summary>
    [Serializable]
    internal sealed class LastRunData
    {
        public int exitCode;

        /// <summary>Empty when the run ended before it had an output folder.</summary>
        public string outputDirectory = "";

        public string finishedAtUtc = "";

        /// <summary>
        /// Why the run did not finish: why it ended before it started, the reason the Editor gave when it stopped the run,
        /// or where the log of an Editor that never started it is. Empty when the run finished or no reason is known.
        /// </summary>
        public string message = "";
    }

    /// <summary>
    /// Reads Library/UniMutation/last-run.json.
    /// </summary>
    internal static class LastRunStore
    {
        /// <summary>
        /// The last run, or null when no run has ended or the file cannot be read.
        /// </summary>
        public static LastRunData LoadOrNull(string projectRoot)
        {
            string path = Path.Combine(projectRoot, "Library", "UniMutation", "last-run.json");
            if (!File.Exists(path))
            {
                return null;
            }

            // The window only shows the last run, so a file it cannot read is no reason to stop it opening.
            try
            {
                return JsonUtility.FromJson<LastRunData>(File.ReadAllText(path));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
