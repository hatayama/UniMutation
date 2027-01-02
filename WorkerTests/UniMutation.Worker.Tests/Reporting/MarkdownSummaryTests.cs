using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        /// Tests credited with no killed or timed-out mutant are listed in ordinal order as candidates to remove, with how
        /// many of the mutants they reach they passed with, which tells how much the result is worth.
        /// </summary>
        [TestMethod]
        public void Build_ListsTestsThatDetectedNoMutant()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.A"),
                ReportFixtures.Ran(1, "TimeoutGuard", "T.B"),
            });

            Section(summary, "## Tests that detected no mutant").ShouldBe("- `T.C`: passed with 2 of the 3 mutants it reaches");
        }

        /// <summary>
        /// A test that did not run with any of the mutants it reaches, for example because its setup failed with each of them, has shown
        /// nothing. So it is not among the tests that detected no mutant, in both kinds of run.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Build_TestThatRanWithNoMutant_IsListedApart(bool findUselessTests)
        {
            ReportInput input = Input();
            input.FindUselessTests = findUselessTests;
            input.Tests.Single(test => test.FullName == "T.C").Tried = 0;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            Section(summary, "## Tests that did not run with any mutant they reach").ShouldBe("- `T.C`");
            Section(summary, "## Tests that detected no mutant").ShouldBe("- `T.B`: passed with 2 of the 3 mutants it reaches");
            Section(summary, "## Tests that run no mutated code").ShouldBe("- `T.D`");
        }

        /// <summary>
        /// A test that failed has shown something, also when it froze the Editor and so did not run to its end with any mutant. When there
        /// is no test that has shown nothing, the summary does not mention any.
        /// </summary>
        [TestMethod]
        public void Build_TestThatFailedWithItsOnlyMutant_IsNotOneThatRanWithNone()
        {
            ReportInput input = Input();
            input.Tests.Single(test => test.FullName == "T.C").Tried = 0;

            string summary = MarkdownSummary.Build(
                input, new List<ReportedMutant> { ReportFixtures.RanWithChecks(0, "Killed", new[] { "T.C" }, new string[0]) });

            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung")
                .ShouldBe("- `T.C`: failed with 1 of the 3 mutants it reaches");
            summary.ShouldNotContain("did not run with any mutant");
        }

        /// <summary>
        /// A test that failed only because the code threw may check nothing, so it is listed with the number of mutants it failed
        /// with. One failed check in any mutant shows that it checks something. The test that a timeout stopped did not check.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Build_ListsTestsWhoseChecksNeverFailed(bool findUselessTests)
        {
            ReportInput input = Input();
            input.FindUselessTests = findUselessTests;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.RanWithChecks(0, "Killed", new[] { "T.A", "T.B" }, new[] { "T.A" }),
                ReportFixtures.RanWithChecks(1, "TimeoutGuard", new[] { "T.A", "T.B" }, new string[0]),
            });

            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung")
                .ShouldBe("- `T.B`: failed with 2 of the 3 mutants it reaches");
            Section(summary, "## Tests that detected no mutant").ShouldNotContain("T.B");
        }

        /// <summary>
        /// A search stops trying a test after a number of mutants, and the mutant that its check would catch may be among those
        /// it reaches but did not run. A test that failed only because the code threw says so when the search stopped it with
        /// mutants left, so that nobody takes it for a test that met them all. A test below the limit, or one with none left,
        /// reads as before.
        /// </summary>
        [TestMethod]
        public void Build_TellsWhenTheSearchStoppedTryingATestWhoseChecksNeverFailed()
        {
            ReportInput input = Input();
            input.FindUselessTests = true;
            input.TriedLimit = 2;
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A", Fixture = "T", Reached = 3, Tried = 2 },
                new TestRecord { FullName = "T.B", Fixture = "T", Reached = 2, Tried = 2 },
                new TestRecord { FullName = "T.C", Fixture = "T", Reached = 3, Tried = 1 },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.RanIn(MutantKind.Precondition, 0, "Killed", new[] { "T.A" }, new string[0]),
                ReportFixtures.RanWithChecks(1, "Killed", new[] { "T.A", "T.B", "T.C" }, new string[0]),
            });

            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung").Split('\n').ShouldBe(new[]
            {
                "- `T.A`: failed with 2 of the 3 mutants it reaches (preconditions: 1, other code: 1); the search stopped trying it after 2",
                "- `T.B`: failed with 1 of the 2 mutants it reaches",
                "- `T.C`: failed with 1 of the 3 mutants it reaches",
            });
        }

        /// <summary>
        /// A mutant in a precondition, or one that empties a whole method, breaks every caller of the code. A test that failed
        /// only with such mutants may check nothing of its own, so it comes first. Each line tells the kinds of the mutants it
        /// failed with, and a test that also failed with other code stays in the second list.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Build_ListsTestsThatFailedOnlyWithBrokenPreconditionsFirst(bool findUselessTests)
        {
            ReportInput input = Input();
            input.FindUselessTests = findUselessTests;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.RanIn(MutantKind.Precondition, 0, "Killed", new[] { "T.A", "T.B" }, new string[0]),
                ReportFixtures.RanIn(MutantKind.WholeBody, 1, "Killed", new[] { "T.A" }, new string[0]),
                ReportFixtures.RanIn(MutantKind.Other, 2, "Killed", new[] { "T.B" }, new string[0]),
            });

            Section(summary, "## Tests that failed only when a precondition or a whole method was broken")
                .ShouldBe("- `T.A`: failed with 2 of the 3 mutants it reaches (preconditions: 1, emptied methods: 1)");
            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung")
                .ShouldBe("- `T.B`: failed with 2 of the 3 mutants it reaches (preconditions: 1, other code: 1)");
            summary.IndexOf("## Tests that failed only when a precondition").ShouldBeLessThan(summary.IndexOf("## Other tests that failed only"));
        }

        /// <summary>
        /// A test that runs no mutated code had nothing to detect. It says nothing about its worth, since it may well test
        /// another assembly, so it is listed apart from the tests that passed although their code was broken.
        /// </summary>
        [TestMethod]
        public void Build_ListsTestsThatReachNoMutantApart()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            Section(summary, "## Tests that run no mutated code").ShouldBe("- `T.D`");
            Section(summary, "## Tests that detected no mutant").ShouldNotContain("T.D");
        }

        /// <summary>
        /// A fixture without a test that runs mutated code has one line with the number of its tests, because most tests are like that when
        /// a run has all those of a project. A fixture with a single test, and one in which another test does run mutated code, list their
        /// tests. A test that was left out is in another list and does not count.
        /// </summary>
        [TestMethod]
        public void Build_FixtureThatRunsNoMutatedCode_HasOneLine()
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A", Fixture = "T", Reached = 3, Tried = 3 },
                new TestRecord { FullName = "T.B", Fixture = "T" },
                new TestRecord { FullName = "T.C", Fixture = "T" },
                new TestRecord { FullName = "V.A", Fixture = "V" },
                new TestRecord { FullName = "U.B(1)", Fixture = "U" },
                new TestRecord { FullName = "U.B(2)", Fixture = "U" },
                new TestRecord { FullName = "U.C", Fixture = "U", FailedWithoutMutants = true },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            Section(summary, "## Tests that run no mutated code").ShouldBe("- `T.B`\n- `T.C`\n- `U`: 2 tests\n- `V.A`");
        }

        /// <summary>
        /// The tests of a fixture whose name is not the start of theirs keep their lines, such as those of a generic fixture, or of one that
        /// is not known. Its name would not tell which tests they are.
        /// </summary>
        [TestMethod]
        [DataRow("Box`1[[System.Int32]]")]
        [DataRow("(unknown)")]
        public void Build_FixtureWithAnotherNameThanItsTests_ListsThem(string fixture)
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "Box<Int32>.A", Fixture = fixture },
                new TestRecord { FullName = "Box<Int32>.B", Fixture = fixture },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Survived") });

            Section(summary, "## Tests that run no mutated code").ShouldBe("- `Box<Int32>.A`\n- `Box<Int32>.B`");
        }

        /// <summary>
        /// The summary of a run that only looked for useless tests leads with them. It has no score and lists no survivors,
        /// because it stopped using a test once it had failed, so most mutants never met the tests that would detect them.
        /// </summary>
        [TestMethod]
        public void Build_FindUselessTests_ReportsOnlyTheTests()
        {
            ReportInput input = Input();
            input.FindUselessTests = true;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.A"),
                ReportFixtures.Ran(1, "Survived"),
                ReportFixtures.Ran(2, "TimeoutGuard", "T.B"),
                ReportFixtures.Ran(3, "Crash"),
                ReportFixtures.NotRun(4, "Pending", ""),
                ReportFixtures.NotRun(5, "CompileError", "rolled back: does not compile"),
            });

            summary.ShouldContain("- Looked only for useless tests: 2 of 4 tests failed with one of the 4 mutants that ran\n");
            Section(summary, "## Tests that detected no mutant").ShouldBe("- `T.C`: passed with 2 of the 3 mutants it reaches");
            Section(summary, "## Tests that run no mutated code").ShouldBe("- `T.D`");
            Section(summary, "## Timeout and runtime errors").ShouldContain("(mutant 3): RuntimeError");
            summary.ShouldNotContain("Mutation score");
            summary.ShouldNotContain("| Survived |");
            summary.ShouldNotContain("## Survived mutants");
            summary.ShouldNotContain("## Tests that are the only detector");
            summary.ShouldNotContain("## Code no test runs");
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
        /// Survived mutants show where they are and what changed; timeouts and runtime errors show where they are, their number
        /// and their reason, so the number does not read as a count.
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
            Section(summary, "## Timeout and runtime errors").ShouldBe(
                "- `Assets/A.cs:3:27` Arithmetic (mutant 1): Timeout, guard: Loop\n" +
                "- `Assets/A.cs:3:27` Arithmetic (mutant 2): RuntimeError, log flood: detail");
        }

        /// <summary>
        /// Code no test runs is summed up per file, in ordinal order, and kept out of the survivors: there is no weak test
        /// to look for, and a target with few tests would fill the list with it. The lines tell where to look.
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

            Section(summary, "## Code no test runs").ShouldBe("- `Assets/0.cs`: 1 mutant(s), line 3\n- `Assets/A.cs`: 2 mutant(s), line 3");
            Section(summary, "## Survived mutants").ShouldBe("None.");
        }

        /// <summary>
        /// The lines of the mutants in a file are joined where they overlap or follow each other, in the order of the file: an
        /// emptied method covers the mutants in it, and the list stays short.
        /// </summary>
        [TestMethod]
        public void Build_UnreachedMutantsOnSeveralLines_JoinsTheLines()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                Unreached(0, 40, 41),
                Unreached(1, 10, 20),
                Unreached(2, 12, 12),
                Unreached(3, 21, 22),
                Unreached(4, 30, 30),
            });

            Section(summary, "## Code no test runs").ShouldBe("- `Assets/A.cs`: 5 mutant(s), lines 10-22, 30, 40-41");
        }

        /// <summary>
        /// The ignored mutants are counted by their reason, the most frequent first: otherwise code that could not be tested looks
        /// like code that was left out on purpose.
        /// </summary>
        [TestMethod]
        public void Build_IgnoredMutants_AreCountedByReason()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.NotRun(0, "Ignored", "left out by --exclude-code"),
                ReportFixtures.NotRun(1, "Ignored", "static context: evaluated once"),
                ReportFixtures.NotRun(2, "Ignored", "static context: evaluated once"),
                ReportFixtures.NotRun(3, "CompileError", "rolled back: does not compile"),
            });

            summary.ShouldContain("Ignored because:\n\n- `static context: evaluated once`: 2\n- `left out by --exclude-code`: 1\n\nMutation score");
            summary.ShouldNotContain("## Changed code that could not be tested");
        }

        /// <summary>
        /// Without an ignored mutant there is no word about the reasons.
        /// </summary>
        [TestMethod]
        public void Build_NoIgnoredMutants_HasNoReasons()
        {
            MarkdownSummary.Build(Input(), new List<ReportedMutant> { ReportFixtures.Ran(0, "Survived") }).ShouldNotContain("Ignored because");
        }

        /// <summary>
        /// Changed code that runs only once comes right after the score, with its lines: the run says nothing about it, and
        /// without a word the summary would look as if nothing was wrong with the change.
        /// </summary>
        [TestMethod]
        public void Build_SinceWithChangedStaticCode_ListsItBeforeTheResults()
        {
            ReportInput input = Input();
            input.Since = "origin/main";
            input.Changes = ChangedLines("Assets/A.cs", (3, 3));

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.NotRun(0, "Ignored", "static context: evaluated once"),
                ReportFixtures.NotRun(1, "Ignored", "static context: evaluated once"),
                ReportFixtures.NotRun(2, "Ignored", "not changed since the revision"),
                ReportFixtures.Ran(3, "RunsOnce"),
            });

            Section(summary, "## Changed code that could not be tested").ShouldBe(
                "It runs only once, as the initial value of a static field and the methods it calls do, so this run does not tell " +
                "whether the tests check it.\n\n" +
                "- `Assets/A.cs`: 3 mutant(s), line 3");
            summary.IndexOf("## Changed code that could not be tested").ShouldBeLessThan(summary.IndexOf("## Changed files"));
        }

        /// <summary>
        /// Code that the tests ran only once is not in the score, and neither a survivor nor code that no test runs.
        /// </summary>
        [TestMethod]
        public void Build_CodeThatRanOnlyOnce_IsOnlyCountedAsIgnored()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.A"),
                ReportFixtures.Ran(1, "RunsOnce"),
            });

            summary.ShouldContain("Ignored because:\n\n- `evaluated once: the tests did not run this code again with the mutant on`: 1\n");
            summary.ShouldContain("Mutation score: 100.0%");
            Section(summary, "## Survived mutants").ShouldBe("None.");
            Section(summary, "## Code no test runs").ShouldBe("None.");
        }

        /// <summary>
        /// When all the changed code could be tested, there is no section about it.
        /// </summary>
        [TestMethod]
        public void Build_SinceWithoutChangedStaticCode_HasNoSectionForIt()
        {
            ReportInput input = Input();
            input.Since = "origin/main";

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.Ran(0, "Killed", "T.A"),
                ReportFixtures.NotRun(1, "Ignored", "not changed since the revision"),
            });

            summary.ShouldNotContain("could not be tested");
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

            Section(summary, "## Timeout and runtime errors").ShouldBe("- `Assets/A.cs:3:27` Arithmetic (mutant 0): RuntimeError, first second third");
        }

        /// <summary>
        /// The summary names every target.
        /// </summary>
        [TestMethod]
        public void Build_SeveralTargets_NamesAll()
        {
            MarkdownSummary.Build(new ReportInput { TargetAssemblies = new[] { "Core" } }, new List<ReportedMutant>())
                .ShouldContain("- Target assembly: `Core`\n");
            MarkdownSummary.Build(new ReportInput { TargetAssemblies = new[] { "Core", "Game" } }, new List<ReportedMutant>())
                .ShouldContain("- Target assemblies: `Core`, `Game`\n");
        }

        /// <summary>
        /// Empty sections say so instead of being left blank.
        /// </summary>
        [TestMethod]
        public void Build_EmptySections_SayNone()
        {
            string summary = MarkdownSummary.Build(new ReportInput { TargetAssemblies = new[] { "Target" } }, new List<ReportedMutant>());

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
            input.Changes.Files = new[] { new ChangedFileRecord { RelativePath = "Assets/A.cs" }, new ChangedFileRecord { RelativePath = "Assets/B.cs" } };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldContain("- Only what changed since: `origin/main`\n");
            Section(summary, "## Changed files").ShouldBe("- `Assets/A.cs`\n- `Assets/B.cs`");
            summary.ShouldNotContain("## Tests that detected no mutant");
            summary.ShouldNotContain("## Tests that run no mutated code");
            summary.ShouldNotContain("T.C");
        }

        /// <summary>
        /// The changed files that no target holds are named, because nothing else in the report tells that the run left them out.
        /// </summary>
        [TestMethod]
        public void Build_SinceWithChangesOutsideTheTargets_ListsThem()
        {
            ReportInput input = Input();
            input.Since = "origin/main";
            input.Changes.OutsideTargets = new[] { "Assets/Other/C.cs", "Tools~/D.cs" };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            Section(summary, "## Changed files that are in no target").ShouldBe(
                "No mutant of these C# files ran, so this run does not tell whether the tests check them. Those of test assemblies are not listed.\n\n" +
                "- `Assets/Other/C.cs`\n- `Tools~/D.cs`");
        }

        /// <summary>
        /// A branch can change hundreds of files elsewhere. Their folders tell where they are, and do not bury the results.
        /// </summary>
        [TestMethod]
        public void Build_SinceWithManyChangesOutsideTheTargets_CountsThemByFolder()
        {
            ReportInput input = Input();
            input.Since = "origin/main";
            input.Changes.OutsideTargets = new[] { "Assets/Other/C.cs", "Assets/Other/D.cs", "Tools~/E.cs" };
            input.Changes.OutsideFolders = new[] { new FolderRecord { Path = "Assets/Other", Files = 2 }, new FolderRecord { Path = "Tools~", Files = 1 } };

            string section = Section(MarkdownSummary.Build(input, new List<ReportedMutant>()), "## Changed files that are in no target");

            section.ShouldContain(" There are 3, so here are only their folders, with each file counted once. `session/prepare-response.json` has them all.\n\n");
            section.ShouldEndWith("\n\n- `Assets/Other`: 2\n- `Tools~`: 1");
        }

        /// <summary>
        /// All the code of a changed member is mutated, such as a table with one new row. The lines that changed are named, too,
        /// also where none of them is.
        /// </summary>
        [TestMethod]
        [DataRow(14, 14, "lines 12-30; only line 14 changed")]
        [DataRow(10, 13, "lines 12-30; only lines 12-13 changed")]
        [DataRow(1, 40, "lines 12-30")]
        [DataRow(31, 40, "lines 12-30; none of these lines changed")]
        public void Build_Since_NamesTheChangedLinesOfUntestedCode(int firstChanged, int lastChanged, string expected)
        {
            ReportInput input = Input();
            input.Since = "origin/main";
            input.Changes = ChangedLines("Assets/A.cs", (firstChanged, lastChanged), (65, 65));
            ReportedMutant table = ReportFixtures.NotRun(0, "Ignored", "static context: evaluated once");
            table.Mutant.StartLine = 12;
            table.Mutant.EndLine = 30;
            ReportedMutant uncovered = ReportFixtures.Ran(1, "NoCoverage");
            uncovered.Mutant.StartLine = 60;
            uncovered.Mutant.EndLine = 70;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { table, uncovered });

            Section(summary, "## Changed code that could not be tested").ShouldEndWith("\n- `Assets/A.cs`: 1 mutant(s), " + expected);
            Section(summary, "## Code no test runs").ShouldBe("- `Assets/A.cs`: 1 mutant(s), lines 60-70; only line 65 changed");
        }

        /// <summary>
        /// The survivors on changed lines come first, because the others may well have survived before the change. One that is long
        /// says which of its lines changed, because its place in the list is that of the first.
        /// </summary>
        [TestMethod]
        public void Build_Since_ListsTheSurvivorsOnChangedLinesFirst()
        {
            ReportInput input = Input();
            input.Since = "origin/main";
            input.Changes = ChangedLines("Assets/A.cs", (1, 2), (8, 9));
            ReportedMutant unchanged = ReportFixtures.Ran(0, "Survived");
            ReportedMutant changed = ReportFixtures.Ran(1, "Survived");
            changed.Mutant.StartLine = 7;
            changed.Mutant.EndLine = 8;
            ReportedMutant whole = ReportFixtures.Ran(2, "Survived");
            whole.Mutant.StartLine = 9;
            whole.Mutant.EndLine = 9;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { unchanged, changed, whole });

            Section(summary, "## Survived mutants").ShouldBe(
                "- `Assets/A.cs:7:27` Arithmetic: `a + 1` → `a - 1` (only line 8 changed)\n" +
                "- `Assets/A.cs:9:27` Arithmetic: `a + 1` → `a - 1`\n" +
                "- `Assets/A.cs:3:27` Arithmetic: `a + 1` → `a - 1` (unchanged line)");
        }

        /// <summary>
        /// Without such files there is no section about them.
        /// </summary>
        [TestMethod]
        public void Build_SinceWithoutChangesOutsideTheTargets_DoesNotMentionThem()
        {
            ReportInput input = Input();
            input.Since = "origin/main";

            MarkdownSummary.Build(input, new List<ReportedMutant>()).ShouldNotContain("in no target");
        }

        /// <summary>
        /// A mutant that empties a method has the whole method as its original text. Only the start of it is written, since the
        /// place tells the rest, and a character of two parts is not cut in half.
        /// </summary>
        [TestMethod]
        public void Build_MutantOfALongText_WritesOnlyItsStart()
        {
            ReportedMutant survivor = ReportFixtures.Ran(0, "Survived");
            survivor.Mutant.OriginalText = new string('a', 199) + "\U0001F600" + new string('b', 20000);
            survivor.Mutant.Replacement = "{}";

            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { survivor });

            Section(summary, "## Survived mutants").ShouldEndWith(": `" + new string('a', 199) + "`… → `{}`");
        }

        /// <summary>
        /// A text that is just short enough is written as it is.
        /// </summary>
        [TestMethod]
        public void Build_MutantOfATextAtTheLimit_WritesAllOfIt()
        {
            ReportedMutant survivor = ReportFixtures.Ran(0, "Survived");
            survivor.Mutant.OriginalText = new string('a', 200);

            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { survivor });

            Section(summary, "## Survived mutants").ShouldContain("`" + new string('a', 200) + "` → ");
        }

        /// <summary>
        /// A test that is the only detector of very many mutants has the first of them and their number.
        /// </summary>
        [TestMethod]
        public void Build_OnlyDetectorOfManyMutants_NamesTheFirstAndCountsTheRest()
        {
            List<ReportedMutant> mutants = Enumerable.Range(0, 23).Select(id => ReportFixtures.Ran(id, "Killed", "T.A")).ToList();

            string summary = MarkdownSummary.Build(Input(), mutants);

            Section(summary, "## Tests that are the only detector of a mutant").ShouldBe(
                "- `T.A`: " + string.Join(", ", Enumerable.Range(0, 20)) + " and 3 more");
        }

        /// <summary>
        /// The summary of a run on the mutants that an earlier one missed says what became of all of them, and lists those that it
        /// did not find. It has no score, which would be that of the missed mutants alone, and leaves out the tests that detected
        /// no mutant: the mutants that they detect did not run.
        /// </summary>
        [TestMethod]
        public void Build_OnlyMissed_AccountsForTheEarlierMutantsInsteadOfUndetectingTests()
        {
            ReportInput input = Input();
            input.ProjectRoot = Path.GetFullPath("project");
            input.OnlyMissed = Path.Combine(input.ProjectRoot, "Library", "UniMutation", "reports", "1");
            input.Missed = new MissedRecord { Earlier = 5, CannotRun = 1, NotFound = new[] { ReportFixtures.Ran(7, "Survived").Mutant } };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldContain(
                "- Only the mutants that no test detected in `Library/UniMutation/reports/1`: 5 there, 3 run again, 1 can no longer run, 1 not found\n");
            Section(summary, "## Missed mutants that were not found").ShouldBe(
                "Their code has changed, or this run leaves out their file, target or mutation type.\n\n" +
                "- `Assets/A.cs:3:27` Arithmetic: `a + 1` → `a - 1`");
            Section(summary, "## Tests that are the only detector of a mutant").ShouldContain("T.A");
            summary.ShouldNotContain("Mutation score");
            summary.ShouldNotContain("## Tests that detected no mutant");
            summary.ShouldNotContain("## Tests that run no mutated code");
        }

        /// <summary>
        /// When every missed mutant was found there is no list of the others, and a report outside the project is named with its
        /// whole path.
        /// </summary>
        [TestMethod]
        public void Build_OnlyMissedAndAllFound_HasNoListOfTheOthers()
        {
            ReportInput input = Input();
            input.ProjectRoot = Path.GetFullPath("project");
            input.OnlyMissed = Path.GetFullPath("elsewhere");
            input.Missed = new MissedRecord { Earlier = 1 };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldContain("in `" + input.OnlyMissed + "`: 1 there, 1 run again, 0 can no longer run, 0 not found\n");
            summary.ShouldNotContain("## Missed mutants that were not found");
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
        /// The summary names the expression that kept files from being mutated, so its score is not taken for that of the whole
        /// target, also when the run only looked for useless tests. Without one it does not mention it.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Build_Exclude_IsNamed(bool findUselessTests)
        {
            ReportInput input = Input();
            input.FindUselessTests = findUselessTests;
            List<ReportedMutant> mutants = new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") };

            MarkdownSummary.Build(input, mutants).ShouldNotContain("not mutated:");
            input.Exclude = "/Generated/";
            MarkdownSummary.Build(input, mutants).ShouldContain("- Files that match were not mutated: `/Generated/`\n");
        }

        /// <summary>
        /// The summary names the expression for the code that was left out and how many mutants that were, so an expression that
        /// matches more than it was meant for is noticed.
        /// </summary>
        [TestMethod]
        public void Build_ExcludeCode_NamesItAndCountsItsMutants()
        {
            ReportInput input = Input();
            input.ExcludeCode = @"^Log\.";
            ReportedMutant leftOut = ReportFixtures.Ran(1, "Killed");
            leftOut.Mutant.StatusReason = "left out by --exclude-code";

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A"), leftOut });

            summary.ShouldContain("- Code that matches was not mutated: `^Log\\.` (1 mutants)\n");
            MarkdownSummary.Build(Input(), new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") }).ShouldNotContain("not mutated:");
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
        /// A test that failed without mutants has a section of its own, in both kinds of run. It is not among the tests that
        /// detected nothing, since it did not run against the mutants.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Build_TestFailedWithoutMutants_IsListedApart(bool findUselessTests)
        {
            ReportInput input = Input();
            input.FindUselessTests = findUselessTests;
            input.Tests.Single(test => test.FullName == "T.C").FailedWithoutMutants = true;

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            Section(summary, "## Tests left out because they fail without mutants").ShouldBe("- `T.C`");
            Section(summary, "## Tests that detected no mutant").ShouldBe("- `T.B`: passed with 2 of the 3 mutants it reaches");
            if (findUselessTests)
            {
                summary.ShouldContain("1 of 3 tests failed with one of the 1 mutants that ran");
            }
        }

        /// <summary>
        /// Nothing is said about failing tests when there were none.
        /// </summary>
        [TestMethod]
        public void Build_NoTestFailedWithoutMutants_HasNoSectionForThem()
        {
            string summary = MarkdownSummary.Build(Input(), new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A") });

            summary.ShouldNotContain("left out");
        }

        /// <summary>
        /// A test that loads an asset may check that and not the code, so it comes after the others that detected no mutant and says so.
        /// The list of the tests that run no mutated code stays as it is.
        /// </summary>
        [TestMethod]
        public void Build_TestThatLoadsAnAsset_ComesLastWithANote()
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A", Fixture = "T", Reached = 3, Tried = 3, LoadsAsset = true },
                new TestRecord { FullName = "T.B", Fixture = "T", Reached = 3, Tried = 3 },
                new TestRecord { FullName = "T.C", Fixture = "T", LoadsAsset = true },
                new TestRecord { FullName = "T.D", Fixture = "T" },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Survived") });

            Section(summary, "## Tests that detected no mutant").ShouldBe(
                "- `T.B`: passed with 3 of the 3 mutants it reaches\n" +
                "- `T.A`: passed with 3 of the 3 mutants it reaches; it loads an asset, which may be what it checks");
            Section(summary, "## Tests that run no mutated code").ShouldBe("- `T.C`\n- `T.D`");
        }

        /// <summary>
        /// When a check of another case of the same test failed with a mutant, only the case that detected none may be one too many, and the
        /// test does not only check an asset. A case that failed only because the code threw says nothing about the others.
        /// </summary>
        [TestMethod]
        public void Build_CaseOfATestWithOtherCasesThatDetect_SaysSo()
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A(0)", Fixture = "T", Method = "A", Reached = 1, Tried = 1, LoadsAsset = true },
                new TestRecord { FullName = "T.A(1)", Fixture = "T", Method = "A", Reached = 1, Tried = 1, LoadsAsset = true },
                new TestRecord { FullName = "U.A(0)", Fixture = "U", Method = "A", Reached = 1, Tried = 1, LoadsAsset = true },
                new TestRecord { FullName = "T.B(0)", Fixture = "T", Method = "B", Reached = 1, Tried = 1 },
                new TestRecord { FullName = "T.B(1)", Fixture = "T", Method = "B", Reached = 1, Tried = 1 },
            };
            ReportedMutant[] mutants =
            {
                ReportFixtures.Ran(0, "Killed", "T.A(1)"),
                ReportFixtures.RanWithChecks(1, "Killed", new[] { "T.B(1)" }, new string[0]),
            };

            string summary = MarkdownSummary.Build(input, mutants);

            Section(summary, "## Tests that detected no mutant").ShouldBe(
                "- `T.A(0)`: passed with 1 of the 1 mutants it reaches; other cases of the test detected mutants\n" +
                "- `T.B(0)`: passed with 1 of the 1 mutants it reaches\n" +
                "- `U.A(0)`: passed with 1 of the 1 mutants it reaches; it loads an asset, which may be what it checks");
        }

        /// <summary>
        /// A test that checks an asset can also run code that throws. In the lists of the tests that failed only for that, it gets the same
        /// note and comes last too.
        /// </summary>
        [TestMethod]
        public void Build_TestThatLoadsAnAssetAndOnlyThrew_ComesLastWithANote()
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A", Fixture = "T", Reached = 3, Tried = 3, LoadsAsset = true },
                new TestRecord { FullName = "T.B", Fixture = "T", Reached = 3, Tried = 3 },
                new TestRecord { FullName = "T.C", Fixture = "T", Reached = 3, Tried = 3, LoadsAsset = true },
                new TestRecord { FullName = "T.D", Fixture = "T", Reached = 3, Tried = 3 },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.RanIn(MutantKind.WholeBody, 0, "Killed", new[] { "T.A", "T.B" }, new string[0]),
                ReportFixtures.RanWithChecks(1, "Killed", new[] { "T.C", "T.D" }, new string[0]),
            });

            Section(summary, "## Tests that failed only when a precondition or a whole method was broken").ShouldBe(
                "- `T.B`: failed with 1 of the 3 mutants it reaches (emptied methods: 1)\n" +
                "- `T.A`: failed with 1 of the 3 mutants it reaches (emptied methods: 1); it loads an asset, which may be what it checks");
            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung").ShouldBe(
                "- `T.D`: failed with 1 of the 3 mutants it reaches\n" +
                "- `T.C`: failed with 1 of the 3 mutants it reaches; it loads an asset, which may be what it checks");
        }

        /// <summary>
        /// When a check of another case of the same test failed with a mutant, a case that failed only because the code threw says so. It
        /// stays in its place, and the note comes after the one about the search that stopped trying it.
        /// </summary>
        [TestMethod]
        public void Build_CaseThatOnlyThrewOfATestWithOtherCasesThatDetect_SaysSo()
        {
            ReportInput input = Input();
            input.FindUselessTests = true;
            input.TriedLimit = 2;
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A(0)", Fixture = "T", Method = "A", Reached = 3, Tried = 2, LoadsAsset = true },
                new TestRecord { FullName = "T.A(1)", Fixture = "T", Method = "A", Reached = 3, Tried = 1, LoadsAsset = true },
                new TestRecord { FullName = "T.B", Fixture = "T", Method = "B", Reached = 3, Tried = 1 },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.RanWithChecks(0, "Killed", new[] { "T.A(0)", "T.B" }, new string[0]),
                ReportFixtures.Ran(1, "Killed", "T.A(1)"),
            });

            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung").ShouldBe(
                "- `T.A(0)`: failed with 1 of the 3 mutants it reaches; the search stopped trying it after 2; other cases of the test " +
                "detected mutants\n" +
                "- `T.B`: failed with 1 of the 3 mutants it reaches");
        }

        /// <summary>
        /// A test that calls more of an assembly that uses the target may be about that one, and run the target only by way of it. In all
        /// three lists it comes after the others and names the assembly, which says more than that it also loads an asset.
        /// </summary>
        [TestMethod]
        public void Build_TestThatCallsMoreOfAnotherAssembly_ComesLastWithItsName()
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A", Fixture = "T", Reached = 3, Tried = 3, MostCalled = "Game.Shop", LoadsAsset = true },
                new TestRecord { FullName = "T.B", Fixture = "T", Reached = 3, Tried = 3 },
                new TestRecord { FullName = "T.C", Fixture = "T", Reached = 3, Tried = 3, MostCalled = "Game.Shop" },
                new TestRecord { FullName = "T.D", Fixture = "T", Reached = 3, Tried = 3 },
                new TestRecord { FullName = "T.E", Fixture = "T", Reached = 3, Tried = 3, MostCalled = "Game.Shop" },
                new TestRecord { FullName = "T.F", Fixture = "T", Reached = 3, Tried = 3 },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant>
            {
                ReportFixtures.RanIn(MutantKind.WholeBody, 0, "Killed", new[] { "T.C", "T.D" }, new string[0]),
                ReportFixtures.RanWithChecks(1, "Killed", new[] { "T.E", "T.F" }, new string[0]),
            });

            Section(summary, "## Tests that detected no mutant").ShouldBe(
                "- `T.B`: passed with 3 of the 3 mutants it reaches\n" +
                "- `T.A`: passed with 3 of the 3 mutants it reaches; it may test `Game.Shop`, which it calls more than any target");
            Section(summary, "## Tests that failed only when a precondition or a whole method was broken").ShouldBe(
                "- `T.D`: failed with 1 of the 3 mutants it reaches (emptied methods: 1)\n" +
                "- `T.C`: failed with 1 of the 3 mutants it reaches (emptied methods: 1); it may test `Game.Shop`, which it calls more than " +
                "any target");
            Section(summary, "## Other tests that failed only when the code threw, logged an error or hung").ShouldBe(
                "- `T.F`: failed with 1 of the 3 mutants it reaches\n" +
                "- `T.E`: failed with 1 of the 3 mutants it reaches; it may test `Game.Shop`, which it calls more than any target");
        }

        /// <summary>
        /// A test with another case that detected a mutant checks the target, so nothing else that it calls speaks for the case that did not.
        /// </summary>
        [TestMethod]
        public void Build_CaseThatCallsMoreOfAnotherAssembly_NamesTheOtherCasesInstead()
        {
            ReportInput input = Input();
            input.Tests = new[]
            {
                new TestRecord { FullName = "T.A(0)", Fixture = "T", Method = "A", Reached = 1, Tried = 1, MostCalled = "Game.Shop" },
                new TestRecord { FullName = "T.A(1)", Fixture = "T", Method = "A", Reached = 1, Tried = 1, MostCalled = "Game.Shop" },
                new TestRecord { FullName = "T.B", Fixture = "T", Method = "B", Reached = 1, Tried = 1 },
            };

            string summary = MarkdownSummary.Build(input, new List<ReportedMutant> { ReportFixtures.Ran(0, "Killed", "T.A(1)") });

            Section(summary, "## Tests that detected no mutant").ShouldBe(
                "- `T.A(0)`: passed with 1 of the 1 mutants it reaches; other cases of the test detected mutants\n" +
                "- `T.B`: passed with 1 of the 1 mutants it reaches");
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

        private static ReportedMutant Unreached(int id, int startLine, int endLine)
        {
            ReportedMutant mutant = ReportFixtures.Ran(id, "NoCoverage");
            mutant.Mutant.StartLine = startLine;
            mutant.Mutant.EndLine = endLine;
            return mutant;
        }

        private static ReportInput Input()
        {
            return new ReportInput
            {
                TargetAssemblies = new[] { "Target" },
                UnityVersion = "6000.0.85f2",
                Tests = new[]
                {
                    new TestRecord { FullName = "T.D", Fixture = "T" },
                    new TestRecord { FullName = "T.B", Fixture = "T", Reached = 3, Tried = 2 },
                    new TestRecord { FullName = "T.A", Fixture = "T", Reached = 3, Tried = 2 },
                    new TestRecord { FullName = "T.C", Fixture = "T", Reached = 3, Tried = 2 },
                },
            };
        }

        private static ChangesRecord ChangedLines(string relativePath, params (int Start, int End)[] lines)
        {
            LineRangeRecord[] ranges = lines.Select(range => new LineRangeRecord { Start = range.Start, End = range.End }).ToArray();
            return new ChangesRecord { Files = new[] { new ChangedFileRecord { RelativePath = relativePath, Lines = ranges } } };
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
