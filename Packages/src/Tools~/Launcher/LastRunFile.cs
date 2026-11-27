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
        /// Writes the run's exit code, output folder and end time, replacing the previous run's.
        /// </summary>
        public static void Write(string projectRoot, int exitCode, string outputDirectory)
        {
            string path = PathFor(projectRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            LastRun lastRun = new LastRun(
                exitCode,
                outputDirectory,
                DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            string json = JsonSerializer.Serialize(lastRun);
            FileRetry.Run(() => File.WriteAllText(path, json));
        }

        // The Editor reads these names with JsonUtility, which matches fields by name.
        private sealed class LastRun
        {
            public LastRun(int exitCode, string outputDirectory, string finishedAtUtc)
            {
                ExitCode = exitCode;
                OutputDirectory = outputDirectory;
                FinishedAtUtc = finishedAtUtc;
            }

            [JsonPropertyName("exitCode")]
            public int ExitCode { get; }

            [JsonPropertyName("outputDirectory")]
            public string OutputDirectory { get; }

            [JsonPropertyName("finishedAtUtc")]
            public string FinishedAtUtc { get; }
        }
    }
}
