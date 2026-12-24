using System;
using System.IO;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Absolute paths of the files UniMutation keeps under a project's Library folder.
    /// </summary>
    internal sealed class SessionPaths
    {
        /// <exception cref="ArgumentException"><paramref name="projectRoot"/> is not an absolute path.</exception>
        public SessionPaths(string projectRoot)
        {
            if (!Path.IsPathRooted(projectRoot))
            {
                throw new ArgumentException("The project root must be an absolute path: '" + projectRoot + "'.");
            }

            ProjectRoot = projectRoot;
            string root = Path.Combine(projectRoot, "Library", "UniMutation");
            SessionDirectory = Path.Combine(root, "session");
            WorkerCacheRoot = Path.Combine(root, "worker");
            ReportsRoot = Path.Combine(root, "reports");
        }

        public string ProjectRoot { get; }

        /// <summary>The folder of one run's files; it exists only while a run is in progress.</summary>
        public string SessionDirectory { get; }

        /// <summary>The folder holding one built worker per cache key.</summary>
        public string WorkerCacheRoot { get; }

        /// <summary>The folder holding the default output folders.</summary>
        public string ReportsRoot { get; }

        public string StatePath => InSession("state.json");

        /// <summary>Holds one line per result, in the order they were recorded.</summary>
        public string ResultsPath => InSession("results.jsonl");

        public string ManifestPath => InSession("manifest.json");

        public string BackupDirectory => InSession("backup");

        public string HeartbeatPath => InSession("heartbeat");

        public string DonePath => InSession("done");

        public string LastExitPath => InSession("last-exit");

        public string CurrentTestPath => InSession("current-test");

        /// <summary>Holds the .NET host's path on its first line and the worker's on its second.</summary>
        public string WorkerCommandPath => InSession("worker-command.txt");

        public string PrepareRequestPath => InSession("prepare-request.json");

        public string PrepareResponsePath => InSession("prepare-response.json");

        public string ReportInputPath => InSession("report-input.json");

        /// <summary>The default output folder of a run started at <paramref name="startedAt"/>.</summary>
        public string DefaultReportDirectory(DateTime startedAt)
        {
            return Path.Combine(ReportsRoot, startedAt.ToString("yyyyMMdd-HHmmss"));
        }

        private string InSession(string name)
        {
            return Path.Combine(SessionDirectory, name);
        }
    }
}
