using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// restore: puts back the files of a session that ended without restoring them, then removes the session.
    /// </summary>
    internal static class RestoreCommand
    {
        public static int Execute(CommandContext context)
        {
            SessionFiles session = context.Session;
            if (!File.Exists(session.ManifestPath))
            {
                context.Out.WriteLine("uni-mutation: nothing to restore");
                DeleteSession(session);
                return ExitCodes.Done;
            }

            string[] command = File.Exists(session.WorkerCommandPath) ? File.ReadAllLines(session.WorkerCommandPath) : new string[0];
            if (command.Length < 2)
            {
                context.Errors.WriteLine("uni-mutation: " + session.ManifestPath + " is there but " + session.WorkerCommandPath
                    + " is not; restore the files by hand from " + session.BackupDirectory);
                return ExitCodes.NotRestored;
            }

            // Line 1 is the dotnet host, line 2 the worker; the worker's own output goes straight to the user.
            ProcessStartInfo startInfo = new ProcessStartInfo(command[0]) { UseShellExecute = false };
            startInfo.ArgumentList.Add(command[1]);
            startInfo.ArgumentList.Add("restore");
            startInfo.ArgumentList.Add(session.ManifestPath);
            int code;
            try
            {
                using Process worker = Process.Start(startInfo)!;
                worker.WaitForExit();
                code = worker.ExitCode;
            }
            catch (Win32Exception exception)
            {
                context.Errors.WriteLine("uni-mutation: restore could not start: " + exception.Message + "; the session is kept in "
                    + session.SessionDirectory);
                return ExitCodes.NotRestored;
            }

            if (code != 0)
            {
                context.Errors.WriteLine("uni-mutation: restore exited " + code + "; the session is kept in " + session.SessionDirectory);
                return ExitCodes.NotRestored;
            }

            DeleteSession(session);
            context.Out.WriteLine("uni-mutation: restored the project's files");
            return ExitCodes.Done;
        }

        private static void DeleteSession(SessionFiles session)
        {
            if (Directory.Exists(session.SessionDirectory))
            {
                FileRetry.Run(() => Directory.Delete(session.SessionDirectory, true));
            }
        }
    }
}
