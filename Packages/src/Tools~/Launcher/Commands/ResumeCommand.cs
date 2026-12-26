using System.Collections.Generic;
using System.IO;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// resume: runs the mutants of a session that was prepared, or interrupted, under the watchdog again.
    /// </summary>
    internal static class ResumeCommand
    {
        public static int Execute(CommandContext context)
        {
            LauncherOptions options = context.Options;
            if (!Directory.Exists(context.Session.SessionDirectory))
            {
                context.Errors.WriteLine("uni-mutation: no session in " + context.Session.SessionDirectory + " to resume");
                return ExitCodes.SessionConflict;
            }

            string? output = context.Session.OutputDirectory();
            if (output == null)
            {
                // Without a state the Editor restores the files and stops; its logs still need a folder.
                output = context.DefaultOutput();
                context.Errors.WriteLine("uni-mutation: " + context.Session.SessionDirectory
                    + " has no state; the Editor will restore the files and stop");
            }

            Directory.CreateDirectory(output);
            LastRunFile.Forget(context.ProjectRoot);
            context.WaitForPid();
            List<string> arguments = context.BatchArguments();
            arguments.Add("-executeMethod");
            arguments.Add(CommandContext.ExecuteMethod);

            WatchdogSettings settings = new WatchdogSettings(
                context.Unity,
                context.ProjectRoot,
                output,
                options.StaleSeconds,
                options.StartupSeconds,
                options.MemoryLimitMb,
                false,
                arguments);
            Watchdog watchdog = new Watchdog(settings, context.Errors, context.Stop, context.UnixSeconds);
            int code = watchdog.Run();
            return AfterWatchdog.Handle(context, code, output, watchdog.LastLog);
        }
    }
}
