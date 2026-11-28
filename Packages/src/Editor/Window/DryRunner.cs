using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UniMutation.Editor.Cli;
using UniMutation.Editor.Preparation;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;
using UniMutation.Editor.Settings;
using UnityEditor;
using UnityEngine;

namespace UniMutation.Editor.Window
{
    /// <summary>
    /// Lists the mutants of the window's settings in this Editor, without changing the project.
    /// </summary>
    internal static class DryRunner
    {
        /// <summary>
        /// Lists the mutants into a new folder under Library/UniMutation/dry-runs and counts them by status.
        /// </summary>
        /// <exception cref="ArgumentException">A setting is not a value the run accepts.</exception>
        /// <exception cref="PrepareFailedException">The target or tests are wrong, or the worker failed.</exception>
        public static DryRunSummary Run(UniMutationSettings settings, SessionPaths paths)
        {
            string output = Path.Combine(
                paths.ProjectRoot, "Library", "UniMutation", "dry-runs", DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            // The batchmode dry run reads the same options, so the window's settings are checked the same way.
            CommandLineOptions options = CommandLineOptions.Parse(new[]
            {
                "-uniMutationDryRun",
                "-uniMutationTarget", settings.target,
                "-uniMutationTests", string.Join(",", settings.tests),
                "-uniMutationOutput", output,
                "-uniMutationMutators", string.Join(",", settings.mutators),
            });
            try
            {
                EditorUtility.DisplayProgressBar("UniMutation", "Listing the mutants...", 0.5f);
                PreparePhase.RunDryRun(options, paths);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            PrepareResponseData response = JsonUtility.FromJson<PrepareResponseData>(
                File.ReadAllText(Path.Combine(output, PreparePhase.DryRunResponseFileName)));
            List<(string Status, int Count)> counts = response.mutants
                .GroupBy(mutant => mutant.status)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => (group.Key, group.Count()))
                .ToList();
            return new DryRunSummary(output, counts);
        }
    }
}
