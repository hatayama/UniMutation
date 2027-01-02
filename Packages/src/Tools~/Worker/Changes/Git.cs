using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Runs the git on the PATH.
    /// </summary>
    internal static class Git
    {
        /// <summary>
        /// Runs git with <paramref name="arguments"/> in <paramref name="folder"/> and waits for it to exit.
        /// </summary>
        /// <exception cref="InvalidRequestException">Git cannot be started.</exception>
        public static GitResult Run(string folder, params string[] arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("git")
            {
                WorkingDirectory = folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                // Git writes paths in UTF-8 on every OS, while the default here is the console's code page on Windows.
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            // Git's messages become part of this tool's, which are in English.
            startInfo.Environment["LC_ALL"] = "C";
            // It goes before the options of a diff, which would have more lines than those that changed.
            startInfo.Environment.Remove("GIT_DIFF_OPTS");
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            try
            {
                using Process process = Process.Start(startInfo)!;
                // Both outputs are read at once; reading one to the end first would block once the other's pipe is full.
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                return new GitResult(process.ExitCode, output.Result, error.Result);
            }
            catch (Win32Exception exception)
            {
                throw new InvalidRequestException("--since needs git, which could not be started: " + exception.Message);
            }
        }
    }

    /// <summary>
    /// How a git command ended, and what it wrote.
    /// </summary>
    internal sealed class GitResult
    {
        public GitResult(int exitCode, string output, string error)
        {
            ExitCode = exitCode;
            Output = output;
            Error = error;
        }

        public int ExitCode { get; }

        public string Output { get; }

        public string Error { get; }
    }
}
