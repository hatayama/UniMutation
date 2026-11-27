using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// The sample the E2E tests mutate, Assets/UniMutationSample, and the session folder of a run on it.
    /// </summary>
    internal static class SampleFiles
    {
        public static string Sample(string project)
        {
            return Path.Combine(project, "Assets", "UniMutationSample");
        }

        public static string Session(string project)
        {
            return Path.Combine(project, "Library", "UniMutation", "session");
        }

        /// <summary>
        /// True when the mutant switch or its .meta is anywhere in the sample. The worker puts the switch next to the
        /// target's assembly definition, so each target of the sample has its own place for it.
        /// </summary>
        public static bool HasMutantSwitch(string project)
        {
            return Directory.EnumerateFiles(Sample(project), "UniMutation.MutantSwitch.g.cs*", SearchOption.AllDirectories).Any();
        }

        /// <summary>
        /// One line per source and assembly definition of the sample: its path relative to the project with '/', and its
        /// SHA-256, in ordinal order of the path. Equal strings mean the sample's code is unchanged.
        /// </summary>
        public static string Checksums(string project)
        {
            IEnumerable<string> files = Directory.GetFiles(Sample(project), "*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".asmdef", StringComparison.Ordinal));
            List<string> lines = files
                .Select(path => Path.GetRelativePath(project, path).Replace('\\', '/') + " " + Sha256(path))
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
            return string.Join("\n", lines);
        }

        private static string Sha256(string path)
        {
            using SHA256 sha = SHA256.Create();
            using FileStream stream = File.OpenRead(path);
            return Convert.ToHexString(sha.ComputeHash(stream));
        }
    }

    /// <summary>
    /// A copy of the sample taken before a test changes it, so a failed test does not leave the sample mutated or broken
    /// for whatever runs next.
    /// </summary>
    internal sealed class SampleBackup
    {
        private readonly string project;
        private readonly string unity;
        private readonly string copy;

        private SampleBackup(string project, string unity, string copy, string before)
        {
            this.project = project;
            this.unity = unity;
            this.copy = copy;
            Before = before;
        }

        /// <summary>
        /// The sample's checksums when the copy was taken.
        /// </summary>
        public string Before { get; }

        /// <summary>
        /// Copies the sample. A session left by an earlier run fails the test first: its sample is mutated, and taking
        /// that as the state to come back to would put the mutants back after the session is restored and gone.
        /// </summary>
        public static SampleBackup Take(string project, string unity)
        {
            if (Directory.Exists(SampleFiles.Session(project)))
            {
                Assert.Fail("a session from an earlier run is in " + SampleFiles.Session(project) + "; restore it first with the restore command");
            }

            string copy = Path.Combine(Path.GetTempPath(), "unimutation-e2e-" + Guid.NewGuid().ToString("N"));
            CopyFolder(SampleFiles.Sample(project), copy);
            return new SampleBackup(project, unity, copy, SampleFiles.Checksums(project));
        }

        /// <summary>
        /// Restores a session the test left behind, and if the sample still differs from the copy, puts the copy back
        /// and removes the session. The copy is removed in either case.
        /// </summary>
        public void RestoreBackup()
        {
            try
            {
                if (File.Exists(Path.Combine(SampleFiles.Session(project), "manifest.json")))
                {
                    Entry.Run(new[] { "restore", "--unity", unity, "--project", project }, TimeSpan.FromMinutes(5));
                }

                if (SampleFiles.Checksums(project) != Before)
                {
                    Directory.Delete(SampleFiles.Sample(project), true);
                    CopyFolder(copy, SampleFiles.Sample(project));
                    if (Directory.Exists(SampleFiles.Session(project)))
                    {
                        Directory.Delete(SampleFiles.Session(project), true);
                    }

                    Console.WriteLine("cleanup: put the sample back from the copy taken at the start");
                }
            }
            finally
            {
                Directory.Delete(copy, true);
            }
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            }

            foreach (string folder in Directory.GetDirectories(from))
            {
                CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
            }
        }
    }
}
