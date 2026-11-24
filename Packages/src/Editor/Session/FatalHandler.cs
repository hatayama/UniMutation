using System;
using System.IO;
using UniMutation.Editor.Worker;
using UnityEditor;
using UnityEngine;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Ends a session that cannot go on: marks it failed, puts the project's files back and exits the Editor.
    /// </summary>
    internal static class FatalHandler
    {
        /// <summary>
        /// Marks the session failed with <paramref name="message"/>, restores the mutated files when the worker changed
        /// any, and exits the Editor with <see cref="RunnerExitCodes.Fatal"/>, even when one of those steps fails.
        /// </summary>
        public static void RestoreAndExit(SessionPaths paths, string message)
        {
            try
            {
                Debug.LogError("[UniMutation] fatal: " + message);
                // Separate attempts, so a state that cannot be saved does not keep the files from being restored.
                Attempt(() => MarkFailed(paths, message));
                Attempt(() => RestoreIfMutated(paths));
            }
            finally
            {
                // The watchdog restores from the manifest if this Editor could not, but only once the Editor has exited.
                EditorApplication.Exit(RunnerExitCodes.Fatal);
            }
        }

        private static void MarkFailed(SessionPaths paths, string message)
        {
            SessionState state = SessionStore.LoadOrNull(paths.StatePath);
            if (state == null)
            {
                return;
            }

            state.phase = SessionState.Failed;
            state.failureReason = message;
            SessionStore.Save(paths.StatePath, state);
        }

        private static void RestoreIfMutated(SessionPaths paths)
        {
            if (!File.Exists(paths.ManifestPath) || !File.Exists(paths.WorkerCommandPath))
            {
                return;
            }

            int exitCode = WorkerClient.FromCommandFile(paths.WorkerCommandPath).Restore(paths.ManifestPath);
            if (exitCode != 0)
            {
                Debug.LogError("[UniMutation] restore exited " + exitCode + "; the session folder keeps the manifest and the backup.");
            }
        }

        private static void Attempt(Action step)
        {
            try
            {
                step();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
