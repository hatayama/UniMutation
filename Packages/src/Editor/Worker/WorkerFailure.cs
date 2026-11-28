using System;
using System.Linq;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// Describes a worker command that failed, for the reason a session or a dry run stops with.
    /// </summary>
    internal static class WorkerFailure
    {
        // Enough for the worker's message and its first diagnostics; the Editor's log keeps the whole output.
        private const int MaxErrorLines = 5;

        /// <summary>
        /// The exit code of <paramref name="command"/> and the first lines the worker wrote to its error output, which
        /// say why it failed, such as the target not compiling outside Unity.
        /// </summary>
        public static string Describe(string command, WorkerProcessResult result)
        {
            string description = "worker " + command + " exited " + result.ExitCode;
            string[] lines = result.StandardError
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(line => line.Trim().Length > 0)
                .ToArray();
            if (lines.Length == 0)
            {
                return description;
            }

            string error = string.Join("\n", lines.Take(MaxErrorLines));
            return description + ": " + error + (lines.Length > MaxErrorLines ? "\n..." : "");
        }
    }
}
