using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Writes a short Markdown summary of a run: the counts and score, the tests worth a second look, and the
    /// mutants that need attention. A run that only looked for useless tests has just the tests and the errors.
    /// </summary>
    internal static class MarkdownSummary
    {
        private static readonly string[] CountedStatuses =
        {
            OutcomeMapping.Killed, OutcomeMapping.Survived, OutcomeMapping.NoCoverage, OutcomeMapping.Timeout,
            OutcomeMapping.RuntimeError, OutcomeMapping.CompileError, OutcomeMapping.Ignored, OutcomeMapping.Pending,
        };

        // A mutant that empties a method has all of it as its original text, and a test can be the only detector of thousands of
        // mutants. One such line would be longer than the rest of the summary, and the other reports have all of it.
        private const int ShownCodeLength = 200;
        private const int ShownIds = 20;

        private const int ShownFiles = 50;

        public static string Build(ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("# UniMutation report\n\n");
            builder.Append(input.TargetAssemblies.Length == 1 ? "- Target assembly: " : "- Target assemblies: ")
                .Append(string.Join(", ", input.TargetAssemblies.Select(InlineCode))).Append('\n');
            builder.Append("- Unity: ").Append(input.UnityVersion).Append('\n');
            if (input.TestFilters.Length > 0)
            {
                builder.Append("- Only the tests that match: ").Append(string.Join(", ", input.TestFilters.Select(InlineCode))).Append('\n');
            }

            bool onlyChanges = input.Since.Length > 0;
            if (onlyChanges)
            {
                builder.Append("- Only what changed since: ").Append(InlineCode(input.Since)).Append('\n');
            }

            if (input.Exclude.Length > 0)
            {
                builder.Append("- Files that match were not mutated: ").Append(InlineCode(input.Exclude)).Append('\n');
            }

            if (input.ExcludeCode.Length > 0)
            {
                builder.Append("- Code that matches was not mutated: ").Append(InlineCode(input.ExcludeCode)).Append(" (")
                    .Append(mutants.Count(mutant => mutant.Mutant.StatusReason == ExcludedCode.Reason)).Append(" mutants)\n");
            }

            bool onlyMissed = input.OnlyMissed.Length > 0;
            if (onlyMissed)
            {
                AppendMissed(builder, input);
            }

            if (input.FindUselessTests)
            {
                AppendSearch(builder, input, mutants);
                AppendFailingTests(builder, input);
                AppendUndetectingTests(builder, input, mutants);
                AppendErrors(builder, mutants);
                return builder.ToString();
            }

            builder.Append('\n');
            AppendCounts(builder, mutants);
            AppendIgnoredReasons(builder, mutants);
            // Of the missed mutants alone, a score would say nothing about the target.
            if (!onlyMissed)
            {
                AppendScore(builder, mutants);
            }

            if (onlyChanges)
            {
                AppendUntestedChanges(builder, mutants);
                AppendChangesOutsideTargets(builder, input.ChangedOutsideTargets);
            }

            AppendFailingTests(builder, input);
            if (onlyMissed)
            {
                // The tests that detected no mutant are not listed here either: those that they detect did not run.
                AppendNotFound(builder, input.Missed.NotFound);
            }
            else if (onlyChanges)
            {
                // The tests that detected no mutant are not listed: most of them test the files that were not mutated,
                // and the list would read as tests to remove.
                AppendSection(builder, "## Changed files", input.ChangedFiles.Select(file => "- " + InlineCode(file)));
            }
            else
            {
                AppendUndetectingTests(builder, input, mutants);
            }

            AppendSection(builder, "## Tests that are the only detector of a mutant", OnlyDetectors(mutants));
            AppendSection(builder, "## Survived mutants", mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.Survived)
                .Select(mutant => "- " + Change(mutant.Mutant)));
            AppendSection(builder, "## Code no test runs", PlacesPerFile(mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.NoCoverage)));
            AppendErrors(builder, mutants);
            return builder.ToString();
        }

        private static void AppendMissed(StringBuilder builder, ReportInput input)
        {
            MissedRecord missed = input.Missed;
            builder.Append("- Only the mutants that no test detected in ").Append(InlineCode(ShortPath(input.ProjectRoot, input.OnlyMissed)))
                .Append(": ").Append(missed.Earlier).Append(" there, ")
                .Append(missed.Earlier - missed.CannotRun - missed.NotFound.Length).Append(" run again, ")
                .Append(missed.CannotRun).Append(" can no longer run, ")
                .Append(missed.NotFound.Length).Append(" not found\n");
        }

        private static string ShortPath(string projectRoot, string path)
        {
            string relative = ProjectPath.Relative(projectRoot, path);
            return relative.StartsWith("..", StringComparison.Ordinal) ? path : relative;
        }

        // Only when there are any, because each of them needs a look.
        private static void AppendNotFound(StringBuilder builder, IReadOnlyCollection<MutantRecord> notFound)
        {
            if (notFound.Count == 0)
            {
                return;
            }

            AppendSection(builder, "## Missed mutants that were not found", notFound
                .Select(mutant => "- " + Change(mutant))
                .Prepend("Their code has changed, or this run leaves out their file, target or mutation type.\n"));
        }

        // No score: a test that has failed once is not used again, so most mutants never meet the tests that detect them.
        private static void AppendSearch(StringBuilder builder, ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            HashSet<string> detectors = Detectors(mutants);
            List<TestRecord> tests = input.Tests.Where(test => !test.FailedWithoutMutants).ToList();
            builder.Append("- Looked only for useless tests: ").Append(tests.Count(test => detectors.Contains(test.FullName)))
                .Append(" of ").Append(tests.Count).Append(" tests failed with one of the ")
                .Append(mutants.Count(mutant => mutant.Result != null)).Append(" mutants that ran\n\n");
        }

        private static void AppendErrors(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            AppendSection(builder, "## Timeout and runtime errors", mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.Timeout || mutant.Reported.Status == OutcomeMapping.RuntimeError)
                .Select(mutant => "- " + Place(mutant.Mutant) + " (mutant " + mutant.Mutant.Id + "): " + mutant.Reported.Status + ", " +
                    OneLine(mutant.Reported.StatusReason)));
        }

        // The location comes first: a bare id read as a count, and it says nothing without opening the outcomes.
        private static string Place(MutantRecord mutant)
        {
            return InlineCode(mutant.RelativePath + ":" + mutant.StartLine + ":" + mutant.StartColumn) + " " + mutant.MutatorName;
        }

        private static string Change(MutantRecord mutant)
        {
            return Place(mutant) + ": " + ShortCode(mutant.OriginalText) + " → " + ShortCode(mutant.Replacement);
        }

        private static string ShortCode(string code)
        {
            if (code.Length <= ShownCodeLength)
            {
                return InlineCode(code);
            }

            // Half of a character of two parts could not be written to the file.
            int length = char.IsHighSurrogate(code[ShownCodeLength - 1]) ? ShownCodeLength - 1 : ShownCodeLength;
            return InlineCode(code.Substring(0, length)) + "…";
        }

        private static void AppendCounts(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            builder.Append("| Status | Count |\n|---|---:|\n");
            foreach (string status in CountedStatuses)
            {
                builder.Append("| ").Append(status).Append(" | ").Append(Count(mutants, status)).Append(" |\n");
            }

            builder.Append('\n');
        }

        // Only when there are any. Without the reasons, code that could not be tested looks like code left out on purpose.
        private static void AppendIgnoredReasons(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            List<string> reasons = mutants
                .Where(mutant => mutant.Reported.Status == OutcomeMapping.Ignored)
                .GroupBy(mutant => mutant.Reported.StatusReason, StringComparer.Ordinal)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => "- " + InlineCode(group.Key) + ": " + group.Count())
                .ToList();
            if (reasons.Count > 0)
            {
                builder.Append("Ignored because:\n\n").Append(string.Join("\n", reasons)).Append("\n\n");
            }
        }

        // Only when there is any, and before the results: these say nothing about it, and would read as if the change was fine.
        private static void AppendUntestedChanges(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            // Those of the unchanged members are ignored for not having changed, so all that are left are in the change.
            List<ReportedMutant> untested = mutants
                .Where(mutant => mutant.Reported.StatusReason == MutantRecords.StaticReason
                    || mutant.Reported.StatusReason == OutcomeMapping.RunsOnceReason)
                .ToList();
            if (untested.Count > 0)
            {
                AppendSection(builder, "## Changed code that could not be tested", PlacesPerFile(untested).Prepend(
                    "It runs only once, as the initial value of a static field and the methods it calls do, so this run does not tell " +
                    "whether the tests check it.\n"));
            }
        }

        // Only when there are any, and next to the other code of the change that the results do not speak for.
        private static void AppendChangesOutsideTargets(StringBuilder builder, IReadOnlyList<string> files)
        {
            if (files.Count == 0)
            {
                return;
            }

            IEnumerable<string> rest = files.Count > ShownFiles ? new[] { "- and " + (files.Count - ShownFiles) + " more" } : Array.Empty<string>();
            AppendSection(builder, "## Changed files that are in no target", files
                .Take(ShownFiles)
                .Select(file => "- " + InlineCode(file))
                .Concat(rest)
                .Prepend("No mutant of these C# files ran, so this run does not tell whether the tests check them. Those of test " +
                    "assemblies are not listed.\n"));
        }

        private static void AppendScore(StringBuilder builder, IReadOnlyList<ReportedMutant> mutants)
        {
            int detected = Count(mutants, OutcomeMapping.Killed) + Count(mutants, OutcomeMapping.Timeout);
            int scored = detected + Count(mutants, OutcomeMapping.Survived) + Count(mutants, OutcomeMapping.NoCoverage);
            string score = scored == 0
                ? "n/a"
                : (100.0 * detected / scored).ToString("F1", CultureInfo.InvariantCulture) + "%";
            builder.Append("Mutation score: ").Append(score).Append(" ((Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage))\n\n");
        }

        // Only when there are any: the other sections are results of every run, and this one is a problem to look into.
        private static void AppendFailingTests(StringBuilder builder, ReportInput input)
        {
            List<string> failing = input.Tests
                .Where(test => test.FailedWithoutMutants)
                .Select(test => test.FullName)
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
            if (failing.Count > 0)
            {
                AppendSection(builder, "## Tests left out because they fail without mutants", failing.Select(name => "- " + InlineCode(name)));
            }
        }

        // Candidates to remove: tests that passed although the code they run was broken. The tests that did not run with a mutant are
        // apart: some reach none and may well test another assembly, and for the others something always came in between.
        private static void AppendUndetectingTests(StringBuilder builder, ReportInput input, IReadOnlyList<ReportedMutant> mutants)
        {
            HashSet<string> detectors = Detectors(mutants);
            List<TestRecord> undetecting = input.Tests
                .Where(test => !test.FailedWithoutMutants && !detectors.Contains(test.FullName))
                .GroupBy(test => test.FullName, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(test => test.FullName, StringComparer.Ordinal)
                .ToList();
            HashSet<string> checking = Checking(mutants);
            TestNotes notes = new TestNotes(input.Tests, checking);
            AppendSection(builder, "## Tests that detected no mutant", undetecting
                .Where(test => test.Tried > 0)
                .OrderBy(notes.MayCheckOther)
                .Select(test => "- " + InlineCode(test.FullName) + ": passed with " + test.Tried + " of the " + test.Reached +
                    " mutants it reaches" + notes.For(test)));
            List<UncheckingTest> unchecking = UncheckingTests(input, mutants, checking, notes);
            AppendSection(builder, "## Tests that failed only when a precondition or a whole method was broken", unchecking
                .Where(test => test.OtherCode == 0)
                .Select(test => test.Line));
            AppendSection(builder, "## Other tests that failed only when the code threw, logged an error or hung", unchecking
                .Where(test => test.OtherCode > 0)
                .Select(test => test.Line));
            AppendUntriedTests(builder, undetecting.Where(test => test.Reached > 0 && test.Tried == 0));
            AppendSection(builder, "## Tests that run no mutated code", IdleTests(input, undetecting.Where(test => test.Reached == 0)));
        }

        // Only when there are any, because they are rare.
        private static void AppendUntriedTests(StringBuilder builder, IEnumerable<TestRecord> untried)
        {
            List<string> lines = untried.Select(test => "- " + InlineCode(test.FullName)).ToList();
            if (lines.Count > 0)
            {
                AppendSection(builder, "## Tests that did not run with any mutant they reach", lines);
            }
        }

        // A fixture with nothing but such tests has one line, because most tests are like that when a run has all those of a project.
        private static IEnumerable<string> IdleTests(ReportInput input, IEnumerable<TestRecord> idle)
        {
            HashSet<string> busyFixtures = input.Tests.Where(test => test.Reached > 0).Select(test => test.Fixture).ToHashSet(StringComparer.Ordinal);
            return idle
                // The name of a generic fixture, or of one that is not known, is not the start of its tests' names and would not tell
                // which they are.
                .GroupBy(test => busyFixtures.Contains(test.Fixture) || !test.FullName.StartsWith(test.Fixture, StringComparison.Ordinal)
                    ? test.FullName
                    : test.Fixture)
                .Select(tests => tests.Count() > 1
                    ? "- " + InlineCode(tests.Key) + ": " + tests.Count() + " tests"
                    : "- " + InlineCode(tests.First().FullName));
        }

        // They may check nothing, because any test that runs the code fails when it throws.
        private static List<UncheckingTest> UncheckingTests(
            ReportInput input, IReadOnlyList<ReportedMutant> mutants, IReadOnlySet<string> checking, TestNotes notes)
        {
            ILookup<string, TestRecord> tests = input.Tests.Where(test => !test.FailedWithoutMutants).ToLookup(test => test.FullName, StringComparer.Ordinal);
            return Detected(mutants)
                .SelectMany(mutant => mutant.Reported.KilledBy.Distinct().Select(name => (Name: name, mutant.Mutant.Kind)))
                .Where(failure => !checking.Contains(failure.Name) && tests.Contains(failure.Name))
                .GroupBy(failure => failure.Name, failure => failure.Kind, StringComparer.Ordinal)
                .Select(kinds => (Test: tests[kinds.Key].First(), Kinds: kinds.ToList()))
                .OrderBy(failed => notes.MayCheckOther(failed.Test))
                .ThenBy(failed => failed.Test.FullName, StringComparer.Ordinal)
                .Select(failed => new UncheckingTest(failed.Test, failed.Kinds, StoppedAfter(input, failed.Test), notes.For(failed.Test)))
                .ToList();
        }

        // The number of mutants after which the search stopped trying the test while it still reached others, or 0. The mutant
        // that its check would catch may be among those, so the line must not read as if the test had met them all.
        private static int StoppedAfter(ReportInput input, TestRecord test)
        {
            return input.TriedLimit > 0 && test.Tried >= input.TriedLimit && test.Reached > test.Tried ? test.Tried : 0;
        }

        // What can speak for a test although none of its checks noticed a mutant.
        private sealed class TestNotes
        {
            private readonly HashSet<(string, string)> checkingMethods;

            public TestNotes(IEnumerable<TestRecord> tests, IReadOnlySet<string> checking)
            {
                checkingMethods = tests
                    .Where(test => test.Method.Length > 0 && checking.Contains(test.FullName))
                    .Select(test => (test.Fixture, test.Method))
                    .ToHashSet();
            }

            // Such a test comes last in its list, because it is the most likely to be right. One whose other cases notice mutants
            // checks the target, whatever else it uses.
            public bool MayCheckOther(TestRecord test)
            {
                return (test.LoadsAsset || test.MostCalled.Length > 0) && !HasCheckingCases(test);
            }

            // The end of the line about the test, or "" when nothing speaks for it.
            public string For(TestRecord test)
            {
                if (HasCheckingCases(test))
                {
                    return "; other cases of the test detected mutants";
                }

                // Before the asset, because it tells what to do: take that assembly as a target, too.
                if (test.MostCalled.Length > 0)
                {
                    return "; it may test " + InlineCode(test.MostCalled) + ", which it calls more than any target";
                }

                return test.LoadsAsset ? "; it loads an asset, which may be what it checks" : "";
            }

            private bool HasCheckingCases(TestRecord test)
            {
                return checkingMethods.Contains((test.Fixture, test.Method));
            }
        }

        // A test that failed only because the code threw, and the kinds of the mutants it failed with.
        private sealed class UncheckingTest
        {
            private readonly TestRecord test;
            private readonly int preconditions;
            private readonly int wholeBodies;
            private readonly int stoppedAfter;
            private readonly string note;

            public UncheckingTest(TestRecord test, IReadOnlyCollection<string> kinds, int stoppedAfter, string note)
            {
                this.test = test;
                this.stoppedAfter = stoppedAfter;
                this.note = note;
                preconditions = kinds.Count(kind => kind == MutantKind.Precondition);
                wholeBodies = kinds.Count(kind => kind == MutantKind.WholeBody);
                OtherCode = kinds.Count - preconditions - wholeBodies;
            }

            public int OtherCode { get; }

            // The kinds only when there is one besides other code, so that the plain case reads as before.
            public string Line
            {
                get
                {
                    string line = "- " + InlineCode(test.FullName) + ": failed with " + (preconditions + wholeBodies + OtherCode) + " of the " +
                        test.Reached + " mutants it reaches";
                    if (preconditions + wholeBodies > 0)
                    {
                        List<string> kinds = new List<string>();
                        AddKind(kinds, "preconditions", preconditions);
                        AddKind(kinds, "emptied methods", wholeBodies);
                        AddKind(kinds, "other code", OtherCode);
                        line += " (" + string.Join(", ", kinds) + ")";
                    }

                    return line + (stoppedAfter > 0 ? "; the search stopped trying it after " + stoppedAfter : "") + note;
                }
            }

            private static void AddKind(List<string> kinds, string kind, int count)
            {
                if (count > 0)
                {
                    kinds.Add(kind + ": " + count);
                }
            }
        }

        // The tests with a check that failed, and not only the code.
        private static HashSet<string> Checking(IReadOnlyList<ReportedMutant> mutants)
        {
            return Detected(mutants).SelectMany(mutant => mutant.Result?.FailedByCheck ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        }

        private static HashSet<string> Detectors(IReadOnlyList<ReportedMutant> mutants)
        {
            return Detected(mutants).SelectMany(mutant => mutant.Reported.KilledBy).ToHashSet(StringComparer.Ordinal);
        }

        // Reasons to keep a test: the mutants nothing else detected.
        private static IEnumerable<string> OnlyDetectors(IReadOnlyList<ReportedMutant> mutants)
        {
            return Detected(mutants)
                .Where(mutant => mutant.Reported.KilledBy.Count == 1)
                .GroupBy(mutant => mutant.Reported.KilledBy[0], StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => "- " + InlineCode(group.Key) + ": " + Ids(group));
        }

        private static string Ids(IEnumerable<ReportedMutant> mutants)
        {
            List<int> ids = mutants.Select(mutant => mutant.Mutant.Id).OrderBy(id => id).ToList();
            string shown = string.Join(", ", ids.Take(ShownIds));
            return ids.Count > ShownIds ? shown + " and " + (ids.Count - ShownIds) + " more" : shown;
        }

        // Per file, not per mutant: what is missing is a test of the code, and the single changes to it add nothing.
        private static IEnumerable<string> PlacesPerFile(IEnumerable<ReportedMutant> mutants)
        {
            return mutants
                .GroupBy(mutant => mutant.Mutant.RelativePath, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => "- " + InlineCode(group.Key) + ": " + group.Count() + " mutant(s), " +
                    Lines(group.Select(mutant => mutant.Mutant)));
        }

        // Joined where they overlap or follow each other, so that a method no test runs is one range and not one per statement.
        private static string Lines(IEnumerable<MutantRecord> mutants)
        {
            List<(int Start, int End)> ranges = new List<(int Start, int End)>();
            foreach (MutantRecord mutant in mutants.OrderBy(mutant => mutant.StartLine))
            {
                int last = ranges.Count - 1;
                if (last >= 0 && mutant.StartLine <= ranges[last].End + 1)
                {
                    ranges[last] = (ranges[last].Start, Math.Max(ranges[last].End, mutant.EndLine));
                    continue;
                }

                ranges.Add((mutant.StartLine, mutant.EndLine));
            }

            bool oneLine = ranges.Count == 1 && ranges[0].Start == ranges[0].End;
            IEnumerable<string> lines = ranges.Select(range => range.Start == range.End ? $"{range.Start}" : $"{range.Start}-{range.End}");
            return (oneLine ? "line " : "lines ") + string.Join(", ", lines);
        }

        private static IEnumerable<ReportedMutant> Detected(IReadOnlyList<ReportedMutant> mutants)
        {
            return mutants.Where(mutant =>
                mutant.Reported.Status == OutcomeMapping.Killed || mutant.Reported.Status == OutcomeMapping.Timeout);
        }

        private static int Count(IReadOnlyList<ReportedMutant> mutants, string status)
        {
            return mutants.Count(mutant => mutant.Reported.Status == status);
        }

        private static void AppendSection(StringBuilder builder, string heading, IEnumerable<string> lines)
        {
            List<string> items = lines.ToList();
            builder.Append(heading).Append("\n\n");
            builder.Append(items.Count == 0 ? "None." : string.Join("\n", items)).Append("\n\n");
        }

        // A line break would end the list item it is written in, so each becomes a space.
        private static string OneLine(string text)
        {
            return text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        }

        // A code span ends at the first run of backticks as long as its fence, so the fence is one longer than the
        // longest run inside.
        private static string InlineCode(string text)
        {
            string flat = OneLine(text);
            int longestRun = 0;
            int run = 0;
            foreach (char character in flat)
            {
                run = character == '`' ? run + 1 : 0;
                longestRun = Math.Max(longestRun, run);
            }

            string fence = new string('`', longestRun + 1);
            string padding = longestRun > 0 ? " " : "";
            return fence + padding + flat + padding + fence;
        }
    }
}
