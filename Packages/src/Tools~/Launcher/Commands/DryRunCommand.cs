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
                "-logFile", Path.Combine(output, "unity-dry-run.log"),
            });
            if (!string.IsNullOrEmpty(options.Mutators))
            {
                arguments.Add("-uniMutationMutators");
                arguments.Add(options.Mutators);
            }

            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            int code;
            try
            {
                using Process editor = Process.Start(startInfo)!;
                editor.WaitForExit();
                code = editor.ExitCode;
            }
            catch (Win32Exception exception)
            {
                context.Errors.WriteLine("uni-mutation: could not launch " + context.Unity + ": " + exception.Message);
                code = ExitCodes.NotStarted;
            }

            context.Out.WriteLine("uni-mutation: output: " + output);
            return code;
        }
    }
}
