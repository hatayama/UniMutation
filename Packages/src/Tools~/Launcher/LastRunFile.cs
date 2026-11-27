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
        /// Writes the run's exit code, output folder, end time and, for a run that ended before it started, the reason,
        /// replacing the previous run's. The output folder is empty when there is none, and so is the reason when the run
        /// started.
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
