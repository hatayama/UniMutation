using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class ReasonTests
    {
        private const string Target = "UniMutation.Sample.Target";
        private const string Tests = "UniMutation.Sample.Tests";

        /// <summary>
        /// A run or a dry run that the Editor stops before any mutant shows the Editor's reason in the terminal, in the
        /// launcher's option names, and leaves the sample as it was.
        /// </summary>
        [TestMethod]
        [DataRow("run", "--tests", "NoSuchTests", "the run stopped: test assembly not found: NoSuchTests")]
        [DataRow("dry-run", "--tests", "NoSuchTests", "the dry run stopped: test assembly not found: NoSuchTests")]
        [DataRow("run", "--guard-seconds", "0", "the run stopped: --guard-seconds must be a whole number of at least 1: '0'.")]
        public void FatalError_ShowsTheEditorsReason(string command, string option, string value, string expected)
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = CleanOutput(project, "e2e-reason");
            string before = SampleFiles.Checksums(project);
            Dictionary<string, string> options = new Dictionary<string, string> { ["--tests"] = Tests, [option] = value };
            List<string> args = new List<string> { command, "--unity", unity, "--project", project, "--target", Target, "--output", output };
            foreach (KeyValuePair<string, string> pair in options)
            {
                args.Add(pair.Key);
                args.Add(pair.Value);
            }

            args.AddRange(E2EEnvironment.ExtraArguments());

            EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

            Assert.AreEqual(4, result.Code, command + " exited " + result.Code + ":\n" + result.Output);
            StringAssert.Contains(result.Output, "uni-mutation: " + expected, result.Output);
            Assert.AreEqual(before, SampleFiles.Checksums(project), "the sample changed");
        }

        /// <summary>
        /// A dry run shows the number of mutants of each status in the table the Editor wrote.
        /// </summary>
        [TestMethod]
        public void DryRun_ShowsTheCountsOfItsTable()
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            string output = CleanOutput(project, "e2e-dry-run-counts");
            List<string> args = new List<string>
            {
                "dry-run", "--unity", unity, "--project", project, "--target", Target, "--tests", Tests, "--output", output,
            };
            args.AddRange(E2EEnvironment.ExtraArguments());

            EntryResult result = Entry.Run(args, TimeSpan.FromMinutes(15));

            Assert.AreEqual(0, result.Code, "dry-run exited " + result.Code + ":\n" + result.Output);
            StringAssert.Contains(result.Output, "uni-mutation: mutants: " + CountsOf(Path.Combine(output, "dry-run.tsv")), result.Output);
        }

        private static string CleanOutput(string project, string name)
        {
            string output = Path.Combine(project, "Library", "UniMutation", "dev", name);
            if (Directory.Exists(output))
            {
                Directory.Delete(output, true);
            }

            return output;
        }

        // Counted here from the table itself, so the test fails when the launcher reads another column than the Editor writes.
        private static string CountsOf(string table)
        {
            string[] lines = File.ReadAllLines(table);
            int column = Array.IndexOf(lines[0].Split('\t'), "catalogStatus");
            Assert.IsTrue(column >= 0, "the table has no catalogStatus column");
            List<string> statuses = lines.Skip(1).Where(line => line.Length > 0).Select(line => line.Split('\t')[column]).ToList();
            Assert.IsTrue(statuses.Count > 0, "the table lists no mutants");
            IEnumerable<string> counts = statuses
                .GroupBy(status => status)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => group.Key + " " + group.Count());
            return statuses.Count + " (" + string.Join(", ", counts) + ")";
        }
    }
}
