using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class MarkdownSummaryTests
    {
        /// <summary>
        /// The summary names the target and Unity, counts each status, and scores detected mutants against all that a
        /// test could have detected, including those no test reaches:
        /// (Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage), with one decimal.
        /// </summary>
        [TestMethod]
        public void Build_CountsStatusesAndScores()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.A"),
                ReportFixtures.Ran(1, "Killed", "T.A", "T.B"),
                ReportFixtures.Ran(2, "TimeoutGuard", "T.B"),
                ReportFixtures.Ran(3, "Survived"),
                ReportFixtures.Ran(4, "Survived"),
                ReportFixtures.Ran(5, "Crash"),
                ReportFixtures.NotRun(6, "CompileError", "rolled back: does not compile"),
                ReportFixtures.NotRun(7, "Ignored", "static context: evaluated once"),
                ReportFixtures.NotRun(8, "Pending", ""),
                ReportFixtures.Ran(9, "NoCoverage"),
            });

            summary.ShouldStartWith("# UniMutation report\n");
            summary.ShouldContain("- Target assembly: `Target`\n");
            summary.ShouldContain("- Unity: 6000.0.85f2\n");
            summary.ShouldContain("| Killed | 2 |\n| Survived | 2 |\n| NoCoverage | 1 |\n| Timeout | 1 |\n| RuntimeError | 1 |\n| CompileError | 1 |\n| Ignored | 1 |\n| Pending | 1 |\n");
            summary.ShouldContain("Mutation score: 50.0% ((Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage))");
        }

        /// <summary>
        /// With no mutant killed, timed out or survived there is nothing to score, so the score is n/a rather than a
        /// division by zero.
        /// </summary>
        [TestMethod]
        public void Build_NothingRan_ScoreIsNotApplicable()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Crash"),
                ReportFixtures.NotRun(1, "CompileError", "rolled back: does not compile"),
            });

            summary.ShouldContain("Mutation score: n/a");
        }

        /// <summary>
        /// Tests credited with no killed or timed-out mutant are listed in ordinal order as candidates to remove.
        /// </summary>
        [TestMethod]
        public void Build_ListsTestsThatDetectedNoMutant()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.A"),
                ReportFixtures.Ran(1, "TimeoutGuard", "T.B"),
            });

            Section(summary, "## Tests that detected no mutant").ShouldBe("- `T.C`\n- `T.D`");
        }

        /// <summary>
        /// A test that is the single detector of some mutants is listed with those mutants' ids; mutants detected by
        /// several tests do not count.
        /// </summary>
        [TestMethod]
        public void Build_ListsOnlyDetectors()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.B"),
                ReportFixtures.Ran(1, "Killed", "T.A", "T.B"),
                ReportFixtures.Ran(2, "Killed", "T.A"),
                ReportFixtures.Ran(3, "TimeoutGuard", "T.B"),
            });

            Section(summary, "## Tests that are the only detector of a mutant").ShouldBe("- `T.A`: 2\n- `T.B`: 0, 3");
        }

        /// <summary>
        /// Survived mutants show where they are and what changed; timeouts and runtime errors show their reason.
        /// </summary>
        [TestMethod]
        public void Build_ListsSurvivorsAndFailures()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Survived"),
                ReportFixtures.Ran(1, "TimeoutGuard", "T.A"),
                ReportFixtures.Ran(2, "LogFlood"),
            });

            Section(summary, "## Survived mutants").ShouldBe("- `Assets/A.cs:3:27` Arithmetic: `a + 1` → `a - 1`");
            Section(summary, "## Timeout and runtime errors").ShouldBe("- 1 Timeout: guard: Loop\n- 2 RuntimeError: log flood: detail");
        }

        /// <summary>
        /// Code no test runs is summed up per file, in ordinal order, and kept out of the survivors: there is no weak test
        /// to look for, and a target with few tests would fill the list with it.
        /// </summary>
        [TestMethod]
        public void Build_CountsUnreachedMutantsPerFile()
        {
            ReportedMutant other = ReportFixtures.Ran(2, "NoCoverage");
            other.Mutant.RelativePath = "Assets/0.cs";

            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "NoCoverage"),
                ReportFixtures.Ran(1, "NoCoverage"),
                other,
            });

            Section(summary, "## Code no test runs").ShouldBe("- `Assets/0.cs`: 1 mutant(s)\n- `Assets/A.cs`: 2 mutant(s)");
            Section(summary, "## Survived mutants").ShouldBe("None.");
        }

        /// <summary>
        /// A reason carrying a multi-line detail, such as an exception message, stays on its list item's line.
        /// </summary>
        [TestMethod]
        public void Build_MultiLineReason_StaysOneItem()
        {
            ReportedMutant mutant = ReportFixtures.Ran(0, "RuntimeError");
            mutant.Result!.Detail = "first\r\nsecond\nthird";

            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                new ReportedMutant(mutant.Mutant, mutant.Result, OutcomeMapping.Map(mutant.Mutant, mutant.Result)),
            });

            Section(summary, "## Timeout and runtime errors").ShouldBe("- 0 RuntimeError: first second third");
        }

        /// <summary>
        /// Empty sections say so instead of being left blank.
        /// </summary>
        [TestMethod]
        public void Build_EmptySections_SayNone()
        {
            string summary = MarkdownSummary.Build(new ReportInput { TargetAssembly = "Target" }, new List<ReportedMutant>());

            Section(summary, "## Survived mutants").ShouldBe("None.");
            Section(summary, "## Tests that detected no mutant").ShouldBe("None.");
        }

        /// <summary>
        /// The summary of a run on the changed sources names the revision and lists those sources, so its score is not
        /// taken for the whole target's. It leaves out the tests that detected no mutant: most of them test the sources
        /// that were not mutated, and would look like tests to remove.
        /// </summary>
        [TestMethod]
        public void Build_Since_ListsTheChangedFilesInsteadOfUndetectingTests()
        {
            ReportInput input = Input();
            input.Since = "origin/main";
            input.ChangedFiles = new[] { "Assets/A.cs", "Assets/B.cs" };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldContain("- Only the files changed since: `origin/main`\n");
            Section(summary, "## Changed files").ShouldBe("- `Assets/A.cs`\n- `Assets/B.cs`");
            summary.ShouldNotContain("## Tests that detected no mutant");
            summary.ShouldNotContain("T.C");
        }

        /// <summary>
        /// The summary of a run with a part of the tests names the filters, so its score is not taken for that of all the
        /// tests. The tests that detected no mutant are still listed, since they are all among those that ran.
        /// </summary>
        [TestMethod]
        public void Build_TestFilters_AreNamed()
        {
            ReportInput input = Input();
            input.TestFilters = new[] { "^Game", "!Slow" };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldContain("- Only the tests that match: `^Game`, `!Slow`\n");
            summary.ShouldContain("## Tests that detected no mutant");
        }

        /// <summary>
        /// The summary of a run with all the tests does not mention filters.
        /// </summary>
        [TestMethod]
        public void Build_NoTestFilters_NamesNone()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldNotContain("Only the tests");
        }

        /// <summary>
        /// The summary of a run on the whole target does not mention changed files.
        /// </summary>
        [TestMethod]
        public void Build_WithoutSince_HasNoChangedFiles()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldNotContain("changed since");
            summary.ShouldNotContain("## Changed files");
        }

        /// <summary>
        /// Code containing backticks or line breaks still renders as one inline code span.
        /// </summary>
        [TestMethod]
        public void Build_CodeWithBackticksAndLineBreaks_StaysOneSpan()
        {
            ReportedMutant mutant = ReportFixtures.Ran(0, "Survived");
            mutant.Mutant.OriginalText = "a +\n `b`";

            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { mutant });

            Section(summary, "## Survived mutants").ShouldBe("- `Assets/A.cs:3:27` Arithmetic: `` a +  `b` `` → `a - 1`");
        }

        private static ReportInput Input()
        {
            return new ReportInput
            {
                TargetAssembly = "Target",
                UnityVersion = "6000.0.85f2",
                Tests = new[]
                {
                    new TestRecord { FullName = "T.D", Fixture = "T" },
                    new TestRecord { FullName = "T.B", Fixture = "T" },
                    new TestRecord { FullName = "T.A", Fixture = "T" },
                    new TestRecord { FullName = "T.C", Fixture = "T" },
                },
            };
        }

        // The lines between a heading and the next heading, without the surrounding blank lines.
        private static string Section(string summary, string heading)
        {
            int start = summary.IndexOf(heading + "\n");
            start.ShouldBeGreaterThanOrEqualTo(0, heading);
            string rest = summary.Substring(start + heading.Length + 1);
            int end = rest.IndexOf("\n## ");
            return (end >= 0 ? rest.Substring(0, end) : rest).Trim('\n');
        }
    }
}
