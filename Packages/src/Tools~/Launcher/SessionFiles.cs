using System;
using System.IO;
using System.Text.Json;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The files of a mutation session under the project's Library folder.
    /// </summary>
    internal sealed class SessionFiles
    {
        public SessionFiles(string projectRoot)
        {
            SessionDirectory = Path.Combine(projectRoot, "Library", "UniMutation", "session");
        }

        public string SessionDirectory { get; }

        public string StatePath => Path.Combine(SessionDirectory, "state.json");

        public string ManifestPath => Path.Combine(SessionDirectory, "manifest.json");

        public string HeartbeatPath => Path.Combine(SessionDirectory, "heartbeat");

        public string DonePath => Path.Combine(SessionDirectory, "done");

        public string LastExitPath => Path.Combine(SessionDirectory, "last-exit");

        public string WorkerCommandPath => Path.Combine(SessionDirectory, "worker-command.txt");

        public string BackupDirectory => Path.Combine(SessionDirectory, "backup");

        /// <summary>
        /// The position of the next mutant in the plan, or -1 when there is no readable state yet.
        /// </summary>
        public int NextIndex()
        {
            return FileRetry.Read(ReadNextIndex, -1);
        }

        /// <summary>
        /// When the runner last wrote its heartbeat, in whole Unix seconds, or 0 when there is no heartbeat.
        /// </summary>
        public long HeartbeatSeconds()
        {
            // GetLastWriteTimeUtc returns a date in 1601 for a missing file instead of failing.
            if (!File.Exists(HeartbeatPath))
            {
                return 0;
            }

            return new DateTimeOffset(File.GetLastWriteTimeUtc(HeartbeatPath)).ToUnixTimeSeconds();
        }

        /// <summary>
        /// The output folder the session was started with, or null when the state does not name one.
        /// </summary>
        public string? OutputDirectory()
        {
            return FileRetry.Read(ReadOutputDirectory, null);
        }

        private int ReadNextIndex()
        {
            using JsonDocument? state = ReadState();
            if (state == null || !state.RootElement.TryGetProperty("nextIndex", out JsonElement value) || !value.TryGetInt32(out int index))
            {
                return -1;
            }

            return index;
        }

        private string? ReadOutputDirectory()
        {
            using JsonDocument? state = ReadState();
            if (state == null || !state.RootElement.TryGetProperty("outputDirectory", out JsonElement value) || value.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            string? output = value.GetString();
            return string.IsNullOrEmpty(output) ? null : output;
        }

        private JsonDocument? ReadState()
        {
            if (!File.Exists(StatePath))
            {
                return null;
            }

            try
            {
                JsonDocument state = JsonDocument.Parse(File.ReadAllText(StatePath));
                if (state.RootElement.ValueKind != JsonValueKind.Object)
                {
                    state.Dispose();
                    return null;
                }

                return state;
            }
            catch (JsonException)
            {
                // The Editor rewrites the state while it runs; a half-written file reads as no state.
                return null;
            }
        }
    }
}
