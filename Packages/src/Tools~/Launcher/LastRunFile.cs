using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Library/UniMutation/last-run.json: how the last run ended, which the Editor window shows when it opens again.
    /// </summary>
    internal static class LastRunFile
    {
        public static string PathFor(string projectRoot)
        {
            return Path.Combine(projectRoot, "Library", "UniMutation", "last-run.json");
        }

        /// <summary>
        /// Removes the previous run's record when a run starts. A run whose launcher is killed writes no record, and the
        /// window would otherwise show the previous run as its result.
        /// </summary>
        public static void Forget(string projectRoot)
        {
            string path = PathFor(projectRoot);
            if (File.Exists(path))
            {
                FileRetry.Run(() => File.Delete(path));
            }
        }

        /// <summary>
        /// Writes the run's exit code, output folder, end time and why it did not finish, replacing the previous run's.
        /// The output folder is empty when there is none, and the reason is empty when the run finished or no reason is
        /// known.
        /// </summary>
        public static void Write(string projectRoot, int exitCode, string outputDirectory, string message)
        {
            string path = PathFor(projectRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            LastRun lastRun = new LastRun(
                exitCode,
                outputDirectory,
                DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                message);
            string json = JsonSerializer.Serialize(lastRun);
            FileRetry.Run(() => File.WriteAllText(path, json));
        }

        // The Editor reads these names with JsonUtility, which matches fields by name.
        private sealed class LastRun
        {
            public LastRun(int exitCode, string outputDirectory, string finishedAtUtc, string message)
            {
                ExitCode = exitCode;
                OutputDirectory = outputDirectory;
                FinishedAtUtc = finishedAtUtc;
                Message = message;
            }

            [JsonPropertyName("exitCode")]
            public int ExitCode { get; }

            [JsonPropertyName("outputDirectory")]
            public string OutputDirectory { get; }

            [JsonPropertyName("finishedAtUtc")]
            public string FinishedAtUtc { get; }

            [JsonPropertyName("message")]
            public string Message { get; }
        }
    }
}
