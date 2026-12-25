using System;
using System.Globalization;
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
        /// How many results the runner has recorded, or -1 when there is no readable state yet.
        /// </summary>
        public int Recorded()
        {
            return FileRetry.Read(ReadRecorded, -1);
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
        /// How many seconds longer than usual the runner may go without a heartbeat after the last one. It asks for them when it
        /// starts something that takes long by itself, such as a slow test.
        /// </summary>
        public int ExtraSeconds()
        {
            return FileRetry.Read(ReadExtraSeconds, 0);
        }

        /// <summary>
        /// The output folder the session was started with, or null when the state does not name one.
        /// </summary>
        public string? OutputDirectory()
        {
            return FileRetry.Read(ReadOutputDirectory, null);
        }

        private int ReadExtraSeconds()
        {
            if (!File.Exists(HeartbeatPath))
            {
                return 0;
            }

            // On Windows any other way of sharing would make the runner fail when it writes the next heartbeat at this moment.
            using FileStream file = new FileStream(HeartbeatPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(file);
            return int.TryParse(reader.ReadToEnd(), NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) ? seconds : 0;
        }

        private int ReadRecorded()
        {
            using JsonDocument? state = ReadState();
            if (state == null || !state.RootElement.TryGetProperty("recorded", out JsonElement value) || !value.TryGetInt32(out int recorded))
            {
                return -1;
            }

            return recorded;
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
