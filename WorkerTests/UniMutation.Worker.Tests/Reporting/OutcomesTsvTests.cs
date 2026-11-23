using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class OutcomesTsvTests
    {
        private string directory = "";

        [TestInitialize]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(directory, true);
        }

        /// <summary>
        /// The catalog has the fixed 12-column header and one row per mutant in id order, with the run columns empty
        /// and the status reason taken from the catalog.
        /// </summary>
        [TestMethod]
        public void WriteCatalog_WritesHeaderAndRowsInIdOrder()
        {
            string path = Path.Combine(directory, "catalog.tsv");

            OutcomesTsv.WriteCatalog(path, new[]
            {
                Record(2, "a < b", "a <= b", "Pending", ""),
                Record(1, "a + b", "a - b", "CompileError", "rolled back: does not compile"),
            });

            File.ReadAllLines(path).ShouldBe(new[]
            {
                "id\trelativePath\tstartLine\tstartColumn\tmutatorName\toriginalText\treplacement\tcatalogStatus\toutcome\treportStatus\tstatusReason\tkilledByCount",
                "1\tAssets/A.cs\t3\t9\tArithmetic\ta + b\ta - b\tCompileError\t\t\trolled back: does not compile\t",
                "2\tAssets/A.cs\t3\t9\tArithmetic\ta < b\ta <= b\tPending\t\t\t\t",
            });
        }

        /// <summary>
        /// Backslashes, tabs, line feeds and carriage returns inside values are escaped so every mutant stays on one
        /// line with 12 columns.
        /// </summary>
        [TestMethod]
        public void WriteCatalog_EscapesSpecialCharacters()
        {
            string path = Path.Combine(directory, "catalog.tsv");

            OutcomesTsv.WriteCatalog(path, new[] { Record(0, "\"a\\b\"\t+\r\nc", "x", "Pending", "") });

            string[] lines = File.ReadAllLines(path);
            lines.Length.ShouldBe(2);
            lines[1].Split('\t').Length.ShouldBe(12);
            lines[1].Split('\t')[5].ShouldBe("\"a\\\\b\"\\t+\\r\\nc");
        }

        /// <summary>
        /// After a run, each row carries the runner's outcome, the mapped status and reason, and how many tests
        /// detected the mutant; a mutant that did not run has no outcome.
        /// </summary>
        [TestMethod]
        public void WriteOutcomes_FillsRunColumns()
        {
            string path = Path.Combine(directory, "outcomes.tsv");

            OutcomesTsv.WriteOutcomes(path, new[]
            {
                ReportFixtures.Ran(0, "Killed", "T.A", "T.B"),
                ReportFixtures.NotRun(1, "CompileError", "rolled back: does not compile"),
                ReportFixtures.NotRun(2, "Pending", ""),
            });

            string[] lines = File.ReadAllLines(path);
            lines.Length.ShouldBe(4);
            lines[1].Split('\t')[7..].ShouldBe(new[] { "Pending", "Killed", "Killed", "2 test(s) failed", "2" });
            lines[2].Split('\t')[7..].ShouldBe(new[] { "CompileError", "", "CompileError", "rolled back: does not compile", "0" });
            lines[3].Split('\t')[7..].ShouldBe(new[] { "Pending", "", "Pending", "not run", "0" });
        }

        /// <summary>
        /// Run columns are escaped like the rest, so a reason with a tab or line break keeps the row on one line.
        /// </summary>
        [TestMethod]
        public void WriteOutcomes_EscapesRunColumns()
        {
            string path = Path.Combine(directory, "outcomes.tsv");
            ReportedMutant mutant = ReportFixtures.NotRun(0, "Ignored", "line one\nline\ttwo");

            OutcomesTsv.WriteOutcomes(path, new[] { mutant });

            string[] lines = File.ReadAllLines(path);
            lines.Length.ShouldBe(2);
            lines[1].Split('\t')[10].ShouldBe("line one\\nline\\ttwo");
        }

        private static MutantRecord Record(int id, string original, string replacement, string status, string reason)
        {
            return new MutantRecord
            {
                Id = id,
                FilePath = "/p/Assets/A.cs",
                RelativePath = "Assets/A.cs",
                MutatorName = "Arithmetic",
                OriginalText = original,
                Replacement = replacement,
                StartLine = 3,
                StartColumn = 9,
                EndLine = 3,
                EndColumn = 14,
                Status = status,
                StatusReason = reason,
            };
        }
    }
}
