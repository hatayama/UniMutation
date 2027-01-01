using System;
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
            PackageInUse package = PackageInUse.FromEnvironment();
            CommandContext? context = null;
            try
            {
                LauncherOptions options = LauncherOptions.Parse(args);
                context = CommandContext.Create(options, output, errors, stop);
                string? outdated = Outdated(package, options.Command, context.ProjectRoot);
                if (outdated != null)
                {
                    errors.WriteLine("uni-mutation: " + outdated);
                    AfterWatchdog.EndedEarly(context, ExitCodes.Usage, outdated);
                    return ExitCodes.Usage;
                }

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
                // The option may be one of the version that the project asks for, and then the usage of this one is no help.
                string? outdated = context == null && args.Count > 0 ? Outdated(package, args[0], LauncherOptions.ProjectIn(args)) : null;
                if (outdated != null)
                {
                    errors.WriteLine("uni-mutation: " + outdated);
                    return ExitCodes.Usage;
                }

                errors.WriteLine("uni-mutation: " + error.Message);
                errors.Write(Usage.Text);
                errors.WriteLine((package.Version.Length > 0 ? "This is UniMutation " + package.Version + ". " : "")
                    + "What the options mean: " + CommandContext.EntryScript() + " --help");
                if (context != null)
                {
                    AfterWatchdog.EndedEarly(context, ExitCodes.Usage, error.Message);
                }

                return ExitCodes.Usage;
            }
        }

        // Only for the commands that begin something: Unity would install the other version in the middle of it. What an earlier run
        // has left is this version's to finish.
        private static string? Outdated(PackageInUse package, string command, string? project)
        {
            bool begins = command == "run" || command == "dry-run" || command == "check";
            return begins && !string.IsNullOrEmpty(project) ? package.Outdated(project) : null;
        }
    }
}
