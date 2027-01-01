using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;
using UniMutation.Worker.Workspace;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class ReportBuilderTests
    {
        private const string OriginalText = "class A\n{\n    int M(int a) { return a + 1; }\n}\n";
        private const string OtherText = "class B { }\n";

        private string root = "";
        private string sourcePath = "";
        private string otherPath = "";
        private string sessionDirectory = "";
        private string manifestPath = "";
        private string outputDirectory = "";

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            string target = Path.Combine(root, "Assets", "Target");
            Directory.CreateDirectory(target);
            sourcePath = Path.Combine(target, "A.cs");
            otherPath = Path.Combine(target, "B.cs");
            File.WriteAllText(sourcePath, OriginalText);
            File.WriteAllText(otherPath, OtherText);
            sessionDirectory = Path.Combine(root, "Library", "UniMutation", "session");
            manifestPath = Path.Combine(sessionDirectory, "manifest.json");
            outputDirectory = Path.Combine(root, "Library", "UniMutation", "reports", "run");
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// The report is written before the project is restored, so a rewritten source is shown from its backup with
        /// its original text, and a file the session did not rewrite is read where it is. All four reports are written
        /// into an output folder that did not exist.
        /// </summary>
        [TestMethod]
        public void Write_WhileApplied_ShowsOriginalSources()
        {
            SessionWorkspace.Apply(sessionDirectory, new GenerationResult(
                new List<MutantRecord>(),
                new[] { new ModifiedFile(sourcePath, ContentHash.Sha256Hex(File.ReadAllBytes(sourcePath)), "class A { /* mutated */ }") },
                Array.Empty<GeneratedSwitch>(),
                Array.Empty<string>(),
                Array.Empty<string>(),
                new MissedRecord()));

            ReportBuilder.Write(Input(), manifestPath, outputDirectory);

            JsonElement files = ReadJson().GetProperty("files");
            files.GetProperty("Assets/Target/A.cs").GetProperty("source").GetString().ShouldBe(OriginalText);
            files.GetProperty("Assets/Target/B.cs").GetProperty("source").GetString().ShouldBe(OtherText);
            Directory.GetFiles(outputDirectory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal)
                .ShouldBe(new[] { "mutation-report.html", "mutation-report.json", "outcomes.tsv", "summary.md" });
        }

        /// <summary>
        /// Without a manifest the project is already restored, so every source is read where it is.
        /// </summary>
        [TestMethod]
        public void Write_NoManifest_ReadsSourcesInPlace()
        {
            ReportBuilder.Write(Input(), manifestPath, outputDirectory);

            ReadJson().GetProperty("files").GetProperty("Assets/Target/A.cs").GetProperty("source").GetString().ShouldBe(OriginalText);
        }

        /// <summary>
        /// Two mutants with the same id cannot both be reported. There are no results, so nothing else in the input is
        /// wrong.
        /// </summary>
        [TestMethod]
        public void Write_DuplicateMutantId_Throws()
        {
            ReportInput input = Input();
            input.Results = Array.Empty<MutantResultRecord>();
            input.Mutants[1].Id = input.Mutants[0].Id;

            Should.Throw<InvalidReportInputException>(() => ReportBuilder.Write(input, manifestPath, outputDirectory));
        }

        /// <summary>
        /// A result for a mutant the catalog does not have, or two results for one mutant, mean the input is broken.
        /// </summary>
        [TestMethod]
        [DataRow(99)]
        [DataRow(0)]
        public void Write_ResultWithoutItsOwnMutant_Throws(int extraResultId)
        {
            ReportInput input = Input();
            input.Results = input.Results.Append(new MutantResultRecord { Id = extraResultId, Outcome = "Survived" }).ToArray();

            Should.Throw<InvalidReportInputException>(() => ReportBuilder.Write(input, manifestPath, outputDirectory));
        }

        /// <summary>
        /// When a report fails to build, nothing is written: here the summary cannot format a survived mutant without
        /// its original text, and the JSON report, which does not need it, must not be left behind alone.
        /// </summary>
        [TestMethod]
        public void Write_FailsWhileBuilding_WritesNothing()
        {
            ReportInput input = Input();
            input.Results = new[] { new MutantResultRecord { Id = 0, Outcome = "Survived" } };
            input.Mutants[0].OriginalText = null!;

            Should.Throw<NullReferenceException>(() => ReportBuilder.Write(input, manifestPath, outputDirectory));

            Directory.Exists(outputDirectory).ShouldBeFalse();
        }

        private ReportInput Input()
        {
            return new ReportInput
            {
                ProjectRoot = root,
                TargetAssemblies = new[] { "Target" },
                UnityVersion = "6000.0.85f2",
                FrameworkVersion = "0.1.0",
                Mutants = new[]
                {
                    new MutantRecord
                    {
                        Id = 0, FilePath = sourcePath, RelativePath = "Assets/Target/A.cs", MutatorName = "Arithmetic",
                        OriginalText = "a + 1", Replacement = "a - 1", StartLine = 3, StartColumn = 27, EndLine = 3,
                        EndColumn = 32, Status = "Pending",
                    },
                    new MutantRecord
                    {
                        Id = 1, FilePath = otherPath, RelativePath = "Assets/Target/B.cs", MutatorName = "Arithmetic",
                        OriginalText = "x", Replacement = "y", StartLine = 1, StartColumn = 1, EndLine = 1, EndColumn = 2,
                        Status = "CompileError", StatusReason = "rolled back: does not compile",
                    },
                },
                Results = new[] { new MutantResultRecord { Id = 0, Outcome = "Killed", FailedTests = new[] { "T.A" } } },
                Tests = new[] { new TestRecord { FullName = "T.A", Fixture = "T" } },
            };
        }

        private JsonElement ReadJson()
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(outputDirectory, "mutation-report.json")));
            return document.RootElement.Clone();
        }
    }
}
