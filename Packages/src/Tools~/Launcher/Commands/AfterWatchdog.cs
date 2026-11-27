using System.IO;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// What run and resume do once the watchdog has finished: keep or move the session, tell the user where the output
    /// is.
    /// </summary>
    internal static class AfterWatchdog
    {
        /// <summary>
        /// Handles the watchdog's exit code and returns the launcher's exit code, which is the same.
        /// </summary>
        public static int Handle(CommandContext context, int code, string output)
        {
            if (code == ExitCodes.Done && !File.Exists(context.Session.DonePath))
            {
                // Prepared with --prepare-only: the session stays for resume.
                context.Out.WriteLine("uni-mutation: prepared; run the mutants with: " + context.EntryCommand("resume"));
                return code;
            }

            if (IsRestored(code) && Directory.Exists(context.Session.SessionDirectory))
            {
                // The watchdog returns these only once the project's files are back, so the session is history now.
                DirectoryMover.Move(context.Session.SessionDirectory, Path.Combine(output, "session"));
            }

            if (code == ExitCodes.NotRestored)
            {
                context.Errors.WriteLine("uni-mutation: the project's files were not restored; fix the conflict and run: "
                    + context.EntryCommand("restore"));
            }

            context.Out.WriteLine("uni-mutation: output: " + output);
            string summary = Path.Combine(output, "summary.md");
            if (File.Exists(summary))
            {
                context.Out.WriteLine("uni-mutation: summary: " + summary);
            }

            return code;
        }

        private static bool IsRestored(int code)
        {
            return code == ExitCodes.Done || code == ExitCodes.NoProgress || code == ExitCodes.Fatal || code == ExitCodes.NotStarted;
        }
    }
}
