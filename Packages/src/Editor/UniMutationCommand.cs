using System;
using System.IO;
using UniMutation.Editor.Cli;
using UniMutation.Editor.Finishing;
using UniMutation.Editor.Preparation;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;
using UniMutation.Editor.Worker;
using UnityEditor;
using UnityEngine;
using SessionState = UniMutation.Editor.Session.SessionState;

namespace UniMutation.Editor
{
    /// <summary>
    /// The only public entry point of UniMutation. The shell entry point runs it through -executeMethod in batchmode,
    /// and the Editor ends with an exit code the watchdog acts on.
    /// </summary>
    public static class UniMutationCommand
    {
        /// <summary>
        /// Runs UniMutation with the options on the Editor's command line.
        /// A dry run lists the mutants into the output folder and exits with 0, or with 4 when it fails.
        /// The first launch of a run mutates the target and exits with 5, so that the watchdog launches the Editor
        /// again on the mutated code. Later launches run the mutants. A launch exits with 0 once the reports are written,
        /// which the first one does when the run is limited to changes that have no mutant to run, or with 4 on a fatal
        /// error after putting the project's files back.
        /// </summary>
        public static void Run()
        {
            SessionPaths paths;
            CommandLineOptions options;
            try
            {
                paths = new SessionPaths(Path.GetDirectoryName(Application.dataPath));
                options = CommandLineOptions.Parse(Environment.GetCommandLineArgs());
            }
            catch (Exception exception)
            {
                // Without the options it is unknown whether this is a dry run, which must never touch a session, so
                // nothing is restored here. For a real run the watchdog restores the files when it sees the exit code.
                Debug.LogException(exception);
                FatalLog.Write(exception.Message);
                EditorApplication.Exit(RunnerExitCodes.Fatal);
                return;
            }

            if (options.DryRun)
            {
                RunDryRun(options, paths);
                return;
            }

            try
            {
                RunSession(options, paths);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                FatalHandler.RestoreAndExit(paths, exception.Message);
            }
        }

        // A dry run never goes through the fatal handler: it would mark a session left for resume as failed and
        // restore its files.
        private static void RunDryRun(CommandLineOptions options, SessionPaths paths)
        {
            try
            {
                PreparePhase.RunDryRun(options, paths);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                FatalLog.Write(exception.Message);
                EditorApplication.Exit(RunnerExitCodes.Fatal);
                return;
            }

            EditorApplication.Exit(RunnerExitCodes.Success);
        }

        private static void RunSession(CommandLineOptions options, SessionPaths paths)
        {
            SessionState state = SessionStore.LoadOrNull(paths);
            if (state == null)
            {
                // The worker rewrites the sources before the state is saved, so an Editor that died in between leaves
                // this; the fatal handler restores the files from the manifest.
                if (File.Exists(paths.ManifestPath))
                {
                    throw new FatalSessionException("state.json is missing but mutated files remain (preparation was interrupted)");
                }

                Prepare(options, paths);
                return;
            }

            if (state.phase == SessionState.Finished)
            {
                // The previous Editor saved the finished state and died before writing the done marker.
                File.WriteAllText(paths.DonePath, "");
                EditorApplication.Exit(RunnerExitCodes.Success);
                return;
            }

            if (state.phase == SessionState.Failed)
            {
                throw new FatalSessionException("session already failed: " + state.failureReason);
            }

            if (state.phase != SessionState.Prepared && state.phase != SessionState.Running)
            {
                throw new FatalSessionException("unexpected phase " + state.phase);
            }

            // After it starts, the Editor builds its search index in import workers, and their memory counts against the limit of
            // the run. Unity keeps at least one. This holds for this Editor only; the project's setting stays as it is.
            AssetDatabase.DesiredWorkerCount = 0;
            // Returns once the runner is on the Editor's update loop; the runner exits the Editor when it ends.
            MutationSession.Start(state, paths);
        }

        private static void Prepare(CommandLineOptions options, SessionPaths paths)
        {
            SessionState prepared = PreparePhase.RunApply(options, paths);
            if (prepared.plan.Count > 0)
            {
                EditorApplication.Exit(RunnerExitCodes.Prepared);
                return;
            }

            // Only a run on the changes since a revision, or on what an earlier run missed, comes here. It finishes as a run with no
            // mutants instead of failing: in CI most branches leave the target alone, and that is no reason for the check to fail.
            Heartbeat heartbeat = new Heartbeat(paths.HeartbeatPath, () => EditorApplication.timeSinceStartup);
            FinishPhase.Run(prepared, paths, WorkerClient.FromCommandFile(paths.WorkerCommandPath), heartbeat);
            EditorApplication.Exit(RunnerExitCodes.Success);
        }
    }
}
