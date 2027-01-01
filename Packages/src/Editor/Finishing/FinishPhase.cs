using System.IO;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;
using UniMutation.Editor.Worker;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UniMutation.Editor.Finishing
{
    /// <summary>
    /// Ends a session in which every mutant ran, or which had none to run: writes the reports, puts the project's files
    /// back and marks the session done.
    /// </summary>
    internal static class FinishPhase
    {
        /// <summary>
        /// Writes the reports into the session's output folder, restores the mutated files, saves the session as
        /// finished and writes the done marker the watchdog waits for.
        /// </summary>
        /// <exception cref="FatalSessionException">The worker could not write the reports or restore the files.</exception>
        public static void Run(SessionState state, SessionPaths paths, WorkerClient worker, Heartbeat heartbeat)
        {
            ReportInputData input = new ReportInputData
            {
                projectRoot = paths.ProjectRoot,
                targetAssemblies = state.targetAssemblies,
                unityVersion = Application.unityVersion,
                frameworkVersion = PackageInfo.FindForAssembly(typeof(UniMutationCommand).Assembly).version,
                testFilters = state.testFilters,
                since = state.since,
                changedFiles = state.changedFiles,
                changedOutsideTargets = state.changedOutsideTargets,
                onlyMissed = state.onlyMissed,
                missed = state.missed,
                exclude = state.exclude,
                excludeCode = state.excludeCode,
                findUselessTests = state.findUselessTests,
                triedLimit = state.findUselessTests ? UselessTestSearch.EnoughMutants : 0,
                mutants = state.catalog.ToArray(),
                results = MutantResults.Join(state.results),
                tests = state.tests.ToArray(),
            };
            File.WriteAllText(paths.ReportInputPath, JsonUtility.ToJson(input));

            // Each worker call blocks the Editor's update, so the heartbeat is written right before it; otherwise the
            // watchdog could take a slow report for a frozen Editor and kill a session that had already finished.
            heartbeat.StepStarts(Heartbeat.Unmeasured);
            // The report reads the original sources from the backup, which the restore deletes, so it comes first.
            int reportExitCode = worker.Report(paths.ReportInputPath, paths.ManifestPath, state.outputDirectory);
            if (reportExitCode != 0)
            {
                throw new FatalSessionException("worker report exited " + reportExitCode);
            }

            heartbeat.StepStarts(Heartbeat.Unmeasured);
            int restoreExitCode = worker.Restore(paths.ManifestPath);
            if (restoreExitCode != 0)
            {
                throw new FatalSessionException("worker restore exited " + restoreExitCode);
            }

            state.phase = SessionState.Finished;
            SessionStore.Save(paths, state);
            File.WriteAllText(paths.DonePath, "");
        }
    }
}
