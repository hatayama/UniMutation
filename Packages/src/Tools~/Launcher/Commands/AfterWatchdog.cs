using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// What run and resume do once the watchdog has finished: keep or move the session, tell the user where the output
    /// is, record the run for the Editor window, and reopen the Editor when asked. Also what a run from the window does
    /// when it ends before the watchdog starts.
    /// </summary>
    internal static class AfterWatchdog
    {
        /// <summary>
        /// Handles the watchdog's exit code and returns the launcher's exit code, which is the same.
        /// <paramref name="editorLog"/> is the log of the last Editor the watchdog launched, or empty when it launched none.
        /// </summary>
        public static int Handle(CommandContext context, int code, string output, string editorLog)
        {
            if (code == ExitCodes.Done && !File.Exists(context.Session.DonePath))
            {
                // Prepared with --prepare-only: the session stays for resume, and there is no run to record yet.
                context.Out.WriteLine("uni-mutation: prepared; run the mutants with: " + context.EntryCommand("resume"));
                ReopenEditorIfAsked(context);
                return code;
            }

            if (code == ExitCodes.Stopped && File.Exists(context.Session.ManifestPath))
            {
                // There is no result to record yet, as after --prepare-only.
                context.Errors.WriteLine("uni-mutation: stopped; the project's files are still mutated");
                context.Errors.WriteLine("uni-mutation: go on with: " + context.EntryCommand("resume"));
                context.Errors.WriteLine("uni-mutation: or put the files back with: " + context.EntryCommand("restore"));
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

            string reason = Explain(context, code, editorLog);
            LastRunFile.Write(context.ProjectRoot, code, output, reason);
            ReopenEditorIfAsked(context);
            return code;
        }

        // Tells the user why a run stopped before it finished, and returns the same for the window, which has no
        // terminal: the Editor's own reason for a fatal error, or where the log of an Editor that never started the run
        // is, since Unity writes why there, such as a compile error in the project. A run that then could not restore
        // the files ends with 7 instead, and still has the same reason.
        private static string Explain(CommandContext context, int code, string log)
        {
            if (code == ExitCodes.Stopped)
            {
                context.Errors.WriteLine("uni-mutation: stopped; the project's files are as they were");
                return "";
            }

            if (code == ExitCodes.Fatal || code == ExitCodes.NotRestored)
            {
                string reason = EditorLog.FatalReason(log);
                if (reason != "")
                {
                    context.Errors.WriteLine("uni-mutation: the run stopped: " + reason);
                    return reason;
                }
            }

            if ((code == ExitCodes.NotStarted || code == ExitCodes.NotRestored) && log != "")
            {
                context.Errors.WriteLine("uni-mutation: see the Editor's log: " + log);
                return "See the Editor's log: " + log;
            }

            return "";
        }

        /// <summary>
        /// For a run from the Editor window (--reopen-editor) that ends before it launches the Editor: records the exit
        /// code with the reason and opens the Editor again, since the window closed it and nobody reads the launcher's
        /// output. A run from a terminal shows the reason there and leaves the last run as it was.
        /// </summary>
        public static void EndedEarly(CommandContext context, int code, string reason)
        {
            if (!context.Options.ReopenEditor)
            {
                return;
            }

            // The project opens again only once the window's Editor has closed.
            context.WaitForPid();
            LastRunFile.Write(context.ProjectRoot, code, "", reason);
            ReopenEditorIfAsked(context);
        }

        private static bool IsRestored(int code)
        {
            return code == ExitCodes.Done || code == ExitCodes.NoProgress || code == ExitCodes.Fatal || code == ExitCodes.NotStarted
                || code == ExitCodes.Stopped;
        }

        /// <summary>
        /// Opens the project in the Editor window again, which then shows the last run. It is not waited for: the Editor
        /// stays open after the launcher exits. After a stop it does not open, because the computer may be shutting down.
        /// </summary>
        private static void ReopenEditorIfAsked(CommandContext context)
        {
            if (!context.Options.ReopenEditor || context.Stop.IsRequested)
            {
                return;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo(context.Unity) { UseShellExecute = false };
            startInfo.ArgumentList.Add("-projectPath");
            startInfo.ArgumentList.Add(context.ProjectRoot);
            startInfo.ArgumentList.Add("-uniMutationShowLastRun");
            try
            {
                using Process? editor = Process.Start(startInfo);
            }
            catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException)
            {
                context.Errors.WriteLine("uni-mutation: could not reopen the Editor: " + exception.Message);
            }
        }
    }
}
