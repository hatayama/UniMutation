using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class CompileFailureTests
    {
        /// <summary>
        /// When the project stops compiling between preparing and resuming a run, the runner never starts, and the
        /// watchdog still puts the sample's files back and moves the session into the output folder.
        /// </summary>
        [TestMethod]
        public void Resume_CompileError_RestoresTheSample()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = Path.Combine(project, "Library", "UniMutation", "dev", "e2e-compile-failure");
            string breaker = Path.Combine(SampleFiles.Sample(project), "Target", "E2EBreak.cs");
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            SampleBackup backup = SampleBackup.Take(project, unity);
            try
            {
                List<string> prepare = new List<string>
                {
                    "run", "--unity", unity, "--project", project,
                    "--target", "UniMutation.Sample.Target", "--tests", "UniMutation.Sample.Tests", "--output", output,
                    "--guard-seconds", "1", "--run-seconds", "10", "--log-limit", "1000", "--stale-seconds", "20", "--prepare-only",
                };
                prepare.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult prepared = Entry.Run(prepare, TimeSpan.FromMinutes(15));
                Assert.AreEqual(0, prepared.Code, "the preparing run exited " + prepared.Code + ":\n" + prepared.Output);
                // Without mutated sources and a manifest, the restore checks below would pass with nothing to restore.
                Assert.AreNotEqual(backup.Before, SampleFiles.Checksums(project), "the sample was not mutated after the preparing run");
                Assert.IsTrue(File.Exists(Path.Combine(SampleFiles.Session(project), "manifest.json")), "the preparing run left no manifest");

                File.WriteAllText(breaker, "#error unimutation e2e compile failure\n");
                List<string> resume = new List<string> { "resume", "--unity", unity, "--project", project, "--stale-seconds", "20" };
                resume.AddRange(E2EEnvironment.ExtraArguments());
                EntryResult resumed = Entry.Run(resume, TimeSpan.FromMinutes(15));
                // 6: the Editor stopped on the compile error before the runner started. 4: the Editor ran the runner on
                // the assemblies of the last good compile, which have no mutant switch, and the runner stopped on that.
                if (resumed.Code != 6 && resumed.Code != 4)
                {
                    Assert.Fail("resume exited " + resumed.Code + ", expected 6 (or 4):\n" + resumed.Output);
                }

                DeleteBreaker(breaker);
                Assert.AreEqual(backup.Before, SampleFiles.Checksums(project), "the sample's sources were not restored");
                string mutantSwitch = SampleFiles.MutantSwitch(project);
                Assert.IsFalse(File.Exists(mutantSwitch) || File.Exists(mutantSwitch + ".meta"), "the mutant switch is still in the sample");
                Assert.IsFalse(Directory.Exists(SampleFiles.Session(project)), "the session should have moved into the output folder");
            }
            finally
            {
                DeleteBreaker(breaker);
                backup.RestoreBackup();
            }
        }

        private static void DeleteBreaker(string breaker)
        {
            File.Delete(breaker);
            File.Delete(breaker + ".meta");
        }
    }
}
