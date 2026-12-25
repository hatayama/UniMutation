using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Recognizes Unity's refusal to open a project that another Editor still holds; a killed Editor may take a moment
    /// to release it.
    /// </summary>
    internal static class ProjectLock
    {
        /// <summary>How long to wait for another Editor to release the project.</summary>
        public const int ReleaseMilliseconds = 5000;

        private static readonly string[] Messages =
        {
            "another Unity instance is running with this project open",
            "Multiple Unity instances cannot open the same project",
        };

        /// <summary>
        /// Whether the Editor log says the project was open in another Editor. A missing or unreadable log says no.
        /// </summary>
        public static bool IsLockedError(string logPath)
        {
            return FileRetry.Read(() => Contains(logPath), false);
        }

        private static bool Contains(string logPath)
        {
            if (!File.Exists(logPath))
            {
                return false;
            }

            // The Editor may still hold the log open for writing.
            using FileStream stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(stream);
            string text = reader.ReadToEnd();
            foreach (string message in Messages)
            {
                if (text.Contains(message))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
