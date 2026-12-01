using System;
using System.Collections.Generic;
using System.Globalization;
using UniMutation.Editor.Settings;

namespace UniMutation.Editor.Entry
{
    /// <summary>
    /// The launcher's arguments for the window's settings.
    /// </summary>
    internal static class LauncherArguments
    {
        /// <summary>
        /// The check the window runs before it closes the Editor: the same options as the run, so the launcher refuses
        /// them now instead of after the Editor has closed.
        /// </summary>
        public static IReadOnlyList<string> ForCheck(UniMutationSettings settings, string unityBinary, string projectRoot)
        {
            List<string> args = new List<string> { "check" };
            args.AddRange(Common(settings, unityBinary, projectRoot));
            return args;
        }

        /// <summary>
        /// The run, which waits for the Editor with <paramref name="editorProcessId"/> to close and opens the project again
        /// when it ends.
        /// </summary>
        public static IReadOnlyList<string> ForRun(UniMutationSettings settings, string unityBinary, string projectRoot, int editorProcessId)
        {
            List<string> args = new List<string> { "run" };
            args.AddRange(Common(settings, unityBinary, projectRoot));
            args.AddRange(new[] { "--reopen-editor", "--wait-for-pid", editorProcessId.ToString(CultureInfo.InvariantCulture) });
            return args;
        }

        private static List<string> Common(UniMutationSettings settings, string unityBinary, string projectRoot)
        {
            List<string> args = new List<string>
            {
                "--unity", unityBinary, "--project", projectRoot, "--target", settings.target, "--tests", string.Join(",", settings.tests),
            };
            if (settings.outputDirectory.Length > 0)
            {
                args.AddRange(new[] { "--output", WithoutTrailingSeparators(settings.outputDirectory) });
            }

            AddIfSet(args, "--guard-seconds", settings.guardSeconds);
            AddIfSet(args, "--run-seconds", settings.runSeconds);
            AddIfSet(args, "--log-limit", settings.logLimit);
            AddIfSet(args, "--stale-seconds", settings.staleSeconds);
            AddIfSet(args, "--memory-limit-mb", settings.memoryLimitMb);
            AddIfSet(args, "--startup-seconds", settings.startupSeconds);
            // Always passed: without it the launcher would use its own defaults, which the window's choice may differ from.
            args.AddRange(new[] { "--mutators", string.Join(",", settings.mutators) });
            return args;
        }

        // Windows PowerShell 5.1 quotes an argument with a space when the entry script passes it on to the launcher, without
        // doubling the backslashes in front of the closing quote, so "C:\My Reports\" would swallow the arguments after it.
        // A root keeps its separator, since "C:" alone means the current folder of that drive.
        private static string WithoutTrailingSeparators(string path)
        {
            string trimmed = path.TrimEnd('\\', '/');
            return trimmed.Length == 0 || trimmed.EndsWith(":", StringComparison.Ordinal) ? path : trimmed;
        }

        // 0 leaves the default of the Editor or the launcher.
        private static void AddIfSet(List<string> args, string option, int value)
        {
            if (value > 0)
            {
                args.AddRange(new[] { option, value.ToString(CultureInfo.InvariantCulture) });
            }
        }
    }
}
