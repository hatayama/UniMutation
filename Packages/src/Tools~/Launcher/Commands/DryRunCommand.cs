using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// dry-run: lists the mutants without changing the project. One Editor launch is enough unless Unity crashes or the project is still
    /// open in another Editor.
    /// </summary>
    internal static class DryRunCommand
    {
        private const string LogName = "unity-dry-run";
        private const int PollMilliseconds = 100;

        // As often as a run launches an Editor that crashes before it has started.
        private const int MaxLaunches = 3;

        public static int Execute(CommandContext context)
        {
            LauncherOptions options = context.Options;
            context.Require(options.Target, "--target");
            context.Require(options.Tests, "--tests");
            string? earlierReport = context.EarlierReport();
            string output = context.PrepareOutput(true);
            List<string> arguments = ArgumentsFor(context, output, earlierReport);
            for (int launch = 1; ; launch++)
            {
                // Each launch has a log of its own, because Unity would write over the one that tells why it crashed.
                string log = Path.Combine(output, LogName + (launch == 1 ? "" : launch.ToString()) + ".log");
                int? code = RunEditor(context, arguments, log);
                if (code == ExitCodes.Done || code == ExitCodes.Fatal)
                {
                    return Finish(context, output, log, code.Value);
                }

                if (context.Stop.HasEndedEditor())
                {
                    context.Errors.WriteLine("uni-mutation: the dry run was stopped");
                    return ExitCodes.Stopped;
                }

                if (!LaunchesAgain(context, code, log, launch))
                {
                    return NotStarted(context, output, log, code);
                }
            }
        }

        private static List<string> ArgumentsFor(CommandContext context, string output, string? earlierReport)
        {
            LauncherOptions options = context.Options;
            List<string> arguments = context.BatchArguments();
            arguments.AddRange(new[]
            {
                "-executeMethod", CommandContext.ExecuteMethod,
                "-uniMutationDryRun",
                "-uniMutationTarget", options.Target!,
                "-uniMutationTests", options.Tests!,
                "-uniMutationOutput", output,
            });
            AddIfGiven(arguments, "-uniMutationMutators", options.Mutators);
            AddIfGiven(arguments, "-uniMutationSince", options.Since);
            AddIfGiven(arguments, "-uniMutationOnlyMissed", earlierReport);
            AddIfGiven(arguments, "-uniMutationExclude", options.Exclude);
            AddIfGiven(arguments, "-uniMutationExcludeCode", options.ExcludeCode);
            return arguments;
        }

        private static void AddIfGiven(List<string> arguments, string name, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                arguments.Add(name);
                arguments.Add(value);
            }
        }

        /// <summary>
        /// Returns the exit code of the Editor once it has ended or the stop has ended it, or null when it could not be launched.
        /// </summary>
        private static int? RunEditor(CommandContext context, List<string> arguments, string log)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(context.Unity) { UseShellExecute = false };
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            startInfo.ArgumentList.Add("-logFile");
            startInfo.ArgumentList.Add(log);
            try
            {
                using Process editor = Process.Start(startInfo)!;
                while (!editor.WaitForExit(PollMilliseconds))
                {
                    if (context.Stop.IsRequested)
                    {
                        ProcessTree.Kill(editor);
                        return ExitCodes.Stopped;
                    }
                }

                return editor.ExitCode;
            }
            catch (Win32Exception exception)
            {
                context.Errors.WriteLine("uni-mutation: could not launch " + context.Unity + ": " + exception.Message);
                return null;
            }
        }

        /// <summary>
        /// Whether to launch the Editor again after the given launch did not run the dry run. Tells the user why, and waits when another
        /// Editor still has the project open.
        /// </summary>
        private static bool LaunchesAgain(CommandContext context, int? code, string log, int launch)
        {
            // Unity aborts, which looks like a crash, when the project is open in another Editor. That one may just be closing, but it can
            // also stay open however often this one is launched.
            if (ProjectLock.IsLockedError(log))
            {
                if (launch > 1)
                {
                    return false;
                }

                context.Errors.WriteLine("uni-mutation: the project is still open in another Editor; waiting before launching again");
                context.Stop.WaitFor(ProjectLock.ReleaseMilliseconds);
                return true;
            }

            // An Editor that cannot compile the project, for example, ends with a code of its own, and would do so again.
            if (code == null || !EditorExit.IsCrash(code.Value) || launch == MaxLaunches)
            {
                return false;
            }

            context.Errors.WriteLine("uni-mutation: Unity crashed with code " + code + "; launching it again. Its log: " + log);
            return true;
        }

        private static int Finish(CommandContext context, string output, string log, int code)
        {
            context.Out.WriteLine("uni-mutation: output: " + output);
            if (code == ExitCodes.Done)
            {
                context.Out.WriteLine("uni-mutation: mutants: " + DryRunTable.Describe(Path.Combine(output, DryRunTable.FileName)));
                foreach (string line in DryRunResponse.DescribeOutsideTargets(Path.Combine(output, DryRunResponse.FileName)))
                {
                    context.Out.WriteLine("uni-mutation: " + line);
                }

                return code;
            }

            string reason = EditorLog.FatalReason(log);
            if (reason != "")
            {
                context.Errors.WriteLine("uni-mutation: the dry run stopped: " + reason);
            }

            return code;
        }

        // The dry run ends with 0 or 4 once it runs, so any other code is Unity's own, from an Editor that exited before it, such as on a
        // compile error in the project. It means the same as 6 does for run.
        private static int NotStarted(CommandContext context, string output, string log, int? code)
        {
            context.Out.WriteLine("uni-mutation: output: " + output);
            if (code != null)
            {
                context.Errors.WriteLine("uni-mutation: the Editor ended with code " + code + " before the dry run had started");
            }

            if (File.Exists(log))
            {
                context.Errors.WriteLine("uni-mutation: see the Editor's log: " + log);
            }

            return ExitCodes.NotStarted;
        }
    }
}
