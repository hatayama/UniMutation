using System;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Worker.Tests.Changes
{
    /// <summary>
    /// A git repository in a new temporary folder, on the branch "work". It is kept apart from the configuration of the
    /// machine, so the user's hooks and commit signing do not run in it.
    /// </summary>
    internal sealed class GitRepository : IDisposable
    {
        private readonly string home;

        public GitRepository()
        {
            home = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            Root = Path.Combine(home, "repository");
            Directory.CreateDirectory(Root);
            File.WriteAllText(Path.Combine(home, "config"), "[user]\n\tname = Test\n\temail = test@example.com\n");
            Git("init", "--quiet");
            Git("checkout", "--quiet", "-b", "work");
        }

        public string Root { get; }

        /// <summary>
        /// Writes a file at a path relative to the repository, with '/', and returns its absolute path.
        /// </summary>
        public string Write(string relativePath, string text)
        {
            string path = Path.GetFullPath(Path.Combine(Root, relativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            return path;
        }

        /// <summary>
        /// Commits everything in the repository.
        /// </summary>
        public void Commit()
        {
            Git("add", "--all");
            Git("commit", "--quiet", "--message", "commit");
        }

        public void Git(params string[] arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("git") { RedirectStandardError = true, WorkingDirectory = Root };
            startInfo.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(home, "config");
            startInfo.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(startInfo)!;
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException("git " + string.Join(" ", arguments) + " exited " + process.ExitCode + ": " + error);
            }
        }

        public void Dispose()
        {
            // Git writes its objects read-only, and Windows does not delete a read-only file.
            foreach (string file in Directory.GetFiles(home, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(home, true);
        }
    }
}
