using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public sealed class MutantGeneratorOnlyMissedTests
    {
        private string root = "";
        private string[] mutatorTypes = { "Arithmetic" };

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-missed-" + Guid.NewGuid().ToString("N"));
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// Only the mutants that survived or that no test ran are to run again. The others stay in the list and say why they do
        /// not run.
        /// </summary>
        [TestMethod]
        public void Generate_SameCode_RunsOnlyTheMissedMutants()
        {
            Write("A.cs", "class A { int M(int a, int b) { return (a + 1) * (b - 2) / 3; } }");
            string report = Report(mutant => mutant.OriginalText switch
            {
                "a + 1" => "Survived",
                "b - 2" => "NoCoverage",
                _ => "Killed",
            });

            GenerationResult result = Generate(report);

            Statuses(result).ShouldBe(new[] { "(a + 1) * (b - 2): Ignored", "(a + 1) * (b - 2) / 3: Ignored", "a + 1: Pending", "b - 2: Pending" }, ignoreOrder: true);
            result.Mutants.Where(mutant => mutant.Status == "Ignored").Select(mutant => mutant.StatusReason).Distinct()
                .ShouldBe(new[] { "not missed in the earlier report" });
            ShouldAddUp(result, 2, 0, 0);
        }

        /// <summary>
        /// The same change can be made in several places. When the file still has as many of them, the first is taken for the first
        /// and so on, also after lines were added above.
        /// </summary>
        [TestMethod]
        public void Generate_SameChangeInSeveralPlaces_FindsTheRightOneAfterItMoved()
        {
            Write("A.cs", "class A\n{\n    int M(int a) { return a + 1; }\n    int N(int a) { return a + 1; }\n    int O(int a) { return a + 1; }\n}\n");
            string report = Report(mutant => mutant.StartLine == 4 ? "Survived" : "Killed");
            Write("A.cs", "class A\n{\n    // new\n    // lines\n    int M(int a) { return a + 1; }\n    int N(int a) { return a + 1; }\n    int O(int a) { return a + 1; }\n}\n");

            GenerationResult result = Generate(report);

            Pending(result).ShouldHaveSingleItem().StartLine.ShouldBe(6);
            ShouldAddUp(result, 1, 0, 0);
        }

        /// <summary>
        /// When the file no longer has as many of the same change, nothing tells which one was missed, so all of them run.
        /// </summary>
        [TestMethod]
        public void Generate_SameChangeInMorePlacesThanBefore_RunsAllOfThem()
        {
            Write("A.cs", "class A\n{\n    int M(int a) { return a + 1; }\n    int N(int a) { return a + 1; }\n}\n");
            string report = Report(mutant => mutant.StartLine == 4 ? "Survived" : "Killed");
            Write("A.cs", "class A\n{\n    int L(int a) { return a + 1; }\n    int M(int a) { return a + 1; }\n    int N(int a) { return a + 1; }\n}\n");

            GenerationResult result = Generate(report);

            Pending(result).Select(mutant => mutant.StartLine).ShouldBe(new[] { 3, 4, 5 });
            ShouldAddUp(result, 1, 0, 0);
        }

        /// <summary>
        /// A missed mutant whose code has changed, or whose file is gone, is not left out without a word.
        /// </summary>
        [TestMethod]
        public void Generate_MissedCodeChanged_ListsItAsNotFound()
        {
            Write("A.cs", "class A { int M(int a) { return a + 1; } int N(int a) { return a - 2; } }");
            Write("B.cs", "class B { int M(int a) { return a * 3; } }");
            string report = Report(_ => "Survived");
            Write("A.cs", "class A { int M(int a) { return a + 10; } int N(int a) { return a - 2; } }");
            File.Delete(Path.Combine(root, "Assets", "Target", "B.cs"));

            GenerationResult result = Generate(report);

            Pending(result).ShouldHaveSingleItem().OriginalText.ShouldBe("a - 2");
            result.Missed.NotFound.Select(mutant => mutant.RelativePath + ": " + mutant.OriginalText + " -> " + mutant.Replacement)
                .ShouldBe(new[] { "Assets/Target/A.cs: a + 1 -> a - 1", "Assets/Target/B.cs: a * 3 -> a / 3" });
            ShouldAddUp(result, 3, 0, 2);
        }

        /// <summary>
        /// A missed mutant that is still there but does not compile any more is counted as one that cannot run.
        /// </summary>
        [TestMethod]
        public void Generate_MissedMutantNoLongerCompiles_IsCountedAsOneThatCannotRun()
        {
            Write("A.cs", "class A { int M(int a, int b) { return a + b; } int N(int a) { return a - 2; } }");
            string report = Report(_ => "Survived");
            Write("A.cs", "class A { string M(string a, string b) { return a + b; } int N(int a) { return a - 2; } }");

            GenerationResult result = Generate(report);

            Statuses(result).ShouldBe(new[] { "a + b: CompileError", "a - 2: Pending" }, ignoreOrder: true);
            ShouldAddUp(result, 2, 1, 0);
        }

        /// <summary>
        /// A file without a missed mutant is not mutated at all, so Unity has less to compile.
        /// </summary>
        [TestMethod]
        public void Generate_FileWithoutAMissedMutant_IsLeftAlone()
        {
            Write("A.cs", "class A { int M(int a) { return a + 1; } }");
            Write("B.cs", "class B { int M(int a) { return a * 3; } }");
            string report = Report(mutant => mutant.OriginalText == "a + 1" ? "NoCoverage" : "Killed");

            GenerationResult result = Generate(report);

            result.Mutants.ShouldHaveSingleItem().RelativePath.ShouldBe("Assets/Target/A.cs");
            Path.GetFileName(result.ModifiedFiles.ShouldHaveSingleItem().Path).ShouldBe("A.cs");
        }

        /// <summary>
        /// Code with line breaks, tabs, backslashes and the text of an escape is found again.
        /// </summary>
        [TestMethod]
        public void Generate_CodeThatTheTableEscapes_IsFound()
        {
            mutatorTypes = new[] { "String", "Conditional", "Block" };
            Write("A.cs", "class A\n{\n    string M(bool a)\n    {\n\t\tstring text = a ? \"\\\\n\\t\" : @\"C:\\new\\table\";\r\n        return text;\n    }\n}\n");
            string report = Report(_ => "Survived");

            GenerationResult result = Generate(report);

            result.Mutants.Count.ShouldBeGreaterThan(3);
            result.Mutants.ShouldAllBe(mutant => mutant.Status == "Pending");
            result.Missed.NotFound.ShouldBeEmpty();
        }

        /// <summary>
        /// A report in which every mutant was detected leaves nothing to run, which is no error.
        /// </summary>
        [TestMethod]
        public void Generate_NothingWasMissed_HasNoMutants()
        {
            Write("A.cs", "class A { int M(int a) { return a + 1; } }");
            string report = Report(_ => "Killed");

            GenerationResult result = Generate(report);

            result.Mutants.ShouldBeEmpty();
            result.ModifiedFiles.ShouldBeEmpty();
            ShouldAddUp(result, 0, 0, 0);
        }

        /// <summary>
        /// A folder without the table of a report, or with another table, is an error.
        /// </summary>
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("id\tname\n1\ta\n")]
        public void Generate_NoReportInTheFolder_Throws(string? table)
        {
            Write("A.cs", "class A { int M(int a) { return a + 1; } }");
            string folder = Path.Combine(root, "report");
            Directory.CreateDirectory(folder);
            if (table != null)
            {
                File.WriteAllText(Path.Combine(folder, "outcomes.tsv"), table);
            }

            InvalidRequestException error = Should.Throw<InvalidRequestException>(() => Generate(folder));

            error.Message.ShouldBe("--only-missed " + folder + ": there is no outcomes.tsv of a UniMutation report");
        }

        /// <summary>
        /// The report of a run that did not try every mutant, such as a search for useless tests, does not tell what the tests miss.
        /// Taken as it is, it would look as if they missed nothing.
        /// </summary>
        [TestMethod]
        public void Generate_ReportOfARunThatLeftMutantsOut_Throws()
        {
            Write("A.cs", "class A { int M(int a) { return a + 1; } int N(int a) { return a - 2; } }");
            string report = Report(mutant => mutant.OriginalText == "a + 1" ? "Killed" : "Pending");

            InvalidRequestException error = Should.Throw<InvalidRequestException>(() => Generate(report));

            error.Message.ShouldBe(
                "--only-missed " + report + ": 1 of its mutants did not run, as in a run with --find-useless-tests, so it does not tell which ones the tests miss");
        }

        private static void ShouldAddUp(GenerationResult result, int earlier, int cannotRun, int notFound)
        {
            result.Missed.Earlier.ShouldBe(earlier);
            result.Missed.CannotRun.ShouldBe(cannotRun);
            result.Missed.NotFound.Length.ShouldBe(notFound);
        }

        private static IEnumerable<string> Statuses(GenerationResult result)
        {
            return result.Mutants.Select(mutant => mutant.OriginalText + ": " + mutant.Status);
        }

        private static IReadOnlyList<MutantRecord> Pending(GenerationResult result)
        {
            return result.Mutants.Where(mutant => mutant.Status == "Pending").ToList();
        }

        // Writes the report of a run on the sources as they are now, in which each mutant got the status that is asked for.
        private string Report(Func<MutantRecord, string> status)
        {
            string folder = Path.Combine(root, "report");
            Directory.CreateDirectory(folder);
            ReportedMutant[] mutants = Generate("").Mutants
                .Select(mutant => new ReportedMutant(mutant, null, new ReportedStatus(status(mutant), "", Array.Empty<string>())))
                .ToArray();
            File.WriteAllText(Path.Combine(folder, "outcomes.tsv"), OutcomesTsv.FormatOutcomes(mutants));
            return folder;
        }

        private GenerationResult Generate(string onlyMissed)
        {
            string folder = Path.Combine(root, "Assets", "Target");
            return MutantGenerator.Generate(new PrepareRequest
            {
                ProjectRoot = root,
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = folder,
                        SourceFiles = Directory.GetFiles(folder, "*.cs"),
                        References = TestCompilation.ReferencePaths().ToArray(),
                        LanguageVersion = "9.0",
                    },
                },
                MutatorTypes = mutatorTypes,
                OnlyMissed = onlyMissed,
                DryRun = true,
                SessionDirectory = Path.Combine(root, "Library", "UniMutation", "session"),
            });
        }

        private void Write(string name, string text)
        {
            string path = Path.Combine(root, "Assets", "Target", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
    }
}
