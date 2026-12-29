using System.Collections.Generic;
using System.IO;
using UniMutation.Launcher.Commands;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The launcher: runs mutation testing on a Unity project with the Editor in batchmode, from a terminal, CI or the
    /// Editor window. The exit codes are listed in ExitCodes.
    /// </summary>
    internal static class LauncherApp
    {
        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter errors, StopRequest stop)
        {
            CommandContext? context = null;
            try
            {
                LauncherOptions options = LauncherOptions.Parse(args);
                context = CommandContext.Create(options, output, errors, stop);
                using StayAwake awake = StayAwake.Begin();
                switch (options.Command)
                {
                    case "run":
                        return RunCommand.Execute(context);
                    case "resume":
                        return ResumeCommand.Execute(context);
                    case "dry-run":
                        return DryRunCommand.Execute(context);
                    case "check":
                        return CheckCommand.Execute(context);
                    default:
                        return RestoreCommand.Execute(context);
                }
            }
            catch (UsageException error)
            {
                errors.WriteLine("uni-mutation: " + error.Message);
                errors.Write(Usage.Text);
                if (context != null)
                {
                    AfterWatchdog.EndedEarly(context, ExitCodes.Usage, error.Message);
                }

                return ExitCodes.Usage;
            }
        }
    }
}
