using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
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
        [DataRow("run", "--test-filter", "(", "the run stopped: --test-filter has an invalid regular expression '(': ")]
        [DataRow("run", "--test-filter", "NoSuchTest", "the run stopped: baseline failed: no EditMode tests ran in UniMutation.Sample.Tests that match NoSuchTest")]
        public void FatalError_ShowsTheEditorsReason(string command, string option, string value, string expected)
        {
            string unity = E2EEnvironment.Unity();
            string project = E2EEnvironment.Project();
            // The dry run has a folder of its own, so that its log is still there when it fails and the next case has run.
            string output = CleanOutput(project, "e2e-reason-" + command);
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
        /// A dry run shows the number of mutants of each status, the same as the worker's response lists.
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
            StringAssert.Contains(result.Output, "uni-mutation: mutants: " + CountsOf(Path.Combine(output, "dry-run.json")), result.Output);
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

        // Counted from the worker's response rather than from the table the launcher reads, so a table the launcher
        // misreads fails the test.
        private static string CountsOf(string response)
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(response));
            List<string> statuses = document.RootElement.GetProperty("mutants").EnumerateArray()
                .Select(mutant => mutant.GetProperty("status").GetString()!)
                .ToList();
            Assert.IsTrue(statuses.Count > 0, "the response lists no mutants");
            IEnumerable<string> counts = statuses
                .GroupBy(status => status)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => group.Key + " " + group.Count());
            return statuses.Count + " (" + string.Join(", ", counts) + ")";
        }
    }
}
