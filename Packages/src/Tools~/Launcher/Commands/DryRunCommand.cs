using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// dry-run: lists the mutants with one Editor launch, without changing the project.
    /// </summary>
    internal static class DryRunCommand
    {
        private const string LogFileName = "unity-dry-run.log";
        private const int PollMilliseconds = 100;

        public static int Execute(CommandContext context)
        {
            LauncherOptions options = context.Options;
            context.Require(options.Target, "--target");
            context.Require(options.Tests, "--tests");
            string output = context.PrepareOutput(true);

            ProcessStartInfo startInfo = new ProcessStartInfo(context.Unity) { UseShellExecute = false };
            List<string> arguments = context.BatchArguments();
            arguments.AddRange(new[]
            {
                "-executeMethod", CommandContext.ExecuteMethod,
                "-uniMutationDryRun",
                "-uniMutationTarget", options.Target!,
                "-uniMutationTests", options.Tests!,
                "-uniMutationOutput", output,
                "-logFile", Path.Combine(output, LogFileName),
            });
            if (!string.IsNullOrEmpty(options.Mutators))
            {
                arguments.Add("-uniMutationMutators");
                arguments.Add(options.Mutators);
            }

            if (!string.IsNullOrEmpty(options.Since))
            {
                arguments.Add("-uniMutationSince");
                arguments.Add(options.Since);
            }

            if (!string.IsNullOrEmpty(options.Exclude))
            {
                arguments.Add("-uniMutationExclude");
                arguments.Add(options.Exclude);
            }

            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            int code;
            try
            {
                using Process editor = Process.Start(startInfo)!;
                while (!editor.WaitForExit(PollMilliseconds))
                {
                    if (context.Stop.IsRequested)
                    {
                        ProcessTree.Kill(editor);
                        context.Errors.WriteLine("uni-mutation: the dry run was stopped");
                        return ExitCodes.Stopped;
                    }
                }

                code = editor.ExitCode;
            }
            catch (Win32Exception exception)
            {
                context.Errors.WriteLine("uni-mutation: could not launch " + context.Unity + ": " + exception.Message);
                code = ExitCodes.NotStarted;
            }

            context.Out.WriteLine("uni-mutation: output: " + output);
            string log = Path.Combine(output, LogFileName);
            if (code == ExitCodes.Done)
            {
                context.Out.WriteLine("uni-mutation: mutants: " + DryRunTable.Describe(Path.Combine(output, DryRunTable.FileName)));
                return code;
            }

            if (code == ExitCodes.Fatal)
            {
                string reason = EditorLog.FatalReason(log);
                if (reason != "")
                {
                    context.Errors.WriteLine("uni-mutation: the dry run stopped: " + reason);
                }

                return code;
            }

            // The dry run ends with 0 or 4 once it runs, so any other code is Unity's own, from an Editor that exited
            // before it, such as on a compile error in the project. It means the same as 6 does for run.
            if (File.Exists(log))
            {
                context.Errors.WriteLine("uni-mutation: see the Editor's log: " + log);
            }

            return ExitCodes.NotStarted;
        }
    }
}
