using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// A git repository of its own for the sample, with the sample as it is now in its only commit. While it exists, git
    /// uses it in this process and in what it starts, so a run compares the sample with that commit whether or not the
    /// project is in a repository, and whatever is not committed there. The rest of the project is ignored.
    /// </summary>
    internal sealed class SampleHistory : IDisposable
    {
        private readonly string folder;
        private readonly Dictionary<string, string?> before = new Dictionary<string, string?>();

        public SampleHistory(string project)
        {
            folder = Path.Combine(Path.GetTempPath(), "unimutation-e2e-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string config = Path.Combine(folder, "config");
            File.WriteAllText(config, "[user]\n\tname = Test\n\temail = test@example.com\n");
            Set("GIT_DIR", Path.Combine(folder, "repository"));
            Set("GIT_WORK_TREE", project);
            // The user's own configuration could run hooks on the commit or sign it.
            Set("GIT_CONFIG_GLOBAL", config);
            Set("GIT_CONFIG_NOSYSTEM", "1");
            try
            {
                Git(project, "init", "--quiet");
                File.WriteAllText(
                    Path.Combine(folder, "repository", "info", "exclude"), "/*\n!/Assets/\n/Assets/*\n!/Assets/UniMutationSample/\n");
                Git(project, "add", "--force", "--", SampleFiles.Sample(project));
                Git(project, "commit", "--quiet", "--message", "sample");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            foreach (KeyValuePair<string, string?> variable in before)
            {
                Environment.SetEnvironmentVariable(variable.Key, variable.Value);
            }

            // Git writes its objects read-only, and Windows does not delete a read-only file.
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(folder, true);
        }

        private void Set(string name, string value)
        {
            before[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        private static void Git(string project, params string[] arguments)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("git") { RedirectStandardError = true, WorkingDirectory = project };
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
    }
}
