using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// A search for useless tests as the session sees it: which tests to run next, which mutant has to be on while they run, and
    /// what to make of how they end. The session runs the test framework, passes on what it reports, and saves the state.
    /// </summary>
    internal sealed class SearchRun
    {
        private readonly SessionState state;
        private readonly TestReach reach;
        private readonly UselessTestSearch search;
        private readonly FailureSource source;
        private readonly bool[] passed;
        private SearchRound round;
        private RoundRun run;
        private RoundPasses passes;
        private RoundResults results;

        /// <param name="state">The saved state. The search goes on from it and keeps in it what it finds out.</param>
        /// <param name="reach">Which tests reach each mutant.</param>
        /// <param name="secondsByName">By full name of every test, how long it takes without mutants.</param>
        /// <param name="source">Tells the failed checks of the tests from other failures.</param>
        /// <param name="passed">Where the running code marks the mutants it passes, by id, during a round. The search clears it.</param>
        public SearchRun(
            SessionState state, TestReach reach, IReadOnlyDictionary<string, double> secondsByName, FailureSource source, bool[] passed)
        {
            this.state = state;
            this.reach = reach;
            this.source = source;
            this.passed = passed;
            search = new UselessTestSearch(reach, secondsByName, state.catalog, state.plan.Except(state.stopped).ToArray(), state.guardSeconds);
            SearchProgress.Continue(search, state);
        }

        /// <summary>The mutant that has to be on now, or <see cref="SearchRound.NoMutant"/>.</summary>
        public int ActiveId => run?.ActiveId ?? SearchRound.NoMutant;

        /// <summary>What to blame when the Editor stops answering now, or null for nothing.</summary>
        public RunningMutant Running => run?.Running;

        /// <summary>
        /// Whether the next round only has the tests again that have just failed without a mutant. What failed them has to be over by then.
        /// </summary>
        public bool RunsFailedAgain => search.RunsFailedAgain;

        /// <summary>Whether the search has to go on in a new Editor, because nothing that this one runs would count.</summary>
        public bool NeedsNewEditor { get; private set; }

        /// <summary>
        /// Starts the next round.
        /// </summary>
        /// <returns>The full names of the tests to run, or null when the search is over.</returns>
        public string[] StartRoundOrNull()
        {
            round = search.NextOrNull();
            if (round == null)
            {
                return null;
            }

            run = new RoundRun(round);
            passes = new RoundPasses(passed);
            results = new RoundResults(round, source, passes.HasMutantRun);
            return round.Tests.ToArray();
        }

        public void SuiteStarted(string name)
        {
            run.SuiteStarted(name);
            if (HasMutantForAll(name))
            {
                passes.StartOver();
            }
        }

        public void SuiteFinished(string name)
        {
            run.SuiteFinished(name);
            if (!HasMutantForAll(name))
            {
                return;
            }

            // Only now, because the one-time teardown can be what comes to the mutant.
            foreach (string test in round.Tests.Where(test => reach.FixtureOf(test) == name))
            {
                passes.Take(test, round.MutantOf(test), reach.MutantsAround(test));
            }
        }

        public void TestStarted(string name)
        {
            run.TestStarted(name);
            if (HasMutantOfItsOwn(name))
            {
                passes.StartOver();
            }
        }

        /// <param name="report">How the test ended.</param>
        /// <param name="guardKind">The kind of the guard that stopped it, or null when none did.</param>
        /// <param name="floodDetail">Tells that it wrote more log messages than the limit, or null when it did not.</param>
        public void TestFinished(TestReport report, string guardKind, string floodDetail)
        {
            run.TestFinished();
            results.Take(report);
            string name = report.FullName;
            if (HasMutantOfItsOwn(name))
            {
                passes.Take(name, round.MutantOf(name), reach.MutantsOf(name).Except(reach.MutantsAround(name)));
            }

            if (guardKind != null)
            {
                results.TakeGuard(report.FullName, guardKind);
            }

            if (floodDetail != null)
            {
                results.TakeLogFlood(report.FullName, floodDetail);
            }
        }

        /// <summary>
        /// Ends a round that ran to its end.
        /// </summary>
        /// <param name="reports">How the tests ended, as the framework tells it at the end. For a test that it repeats, that can differ from
        /// what it told while the test ran.</param>
        /// <exception cref="FatalSessionException">A test has no result.</exception>
        public void Complete(IEnumerable<TestReport> reports)
        {
            foreach (TestReport report in reports)
            {
                results.Take(report);
            }

            IReadOnlyList<(string Test, MutantResultData Result)> ended = Ended();
            string[] missing = round.Tests.Except(ended.Select(result => result.Test)).ToArray();
            if (missing.Length > 0)
            {
                // The search would take a test that did not run for one that notices nothing.
                throw new FatalSessionException("the test framework has no result of " + string.Join(", ", missing));
            }

            Record(ended);
        }

        /// <summary>
        /// Ends a round whose results say nothing. Its tests run again in a later one.
        /// </summary>
        public void Drop()
        {
            EndRound();
        }

        /// <summary>
        /// Ends a round that had to be stopped. The mutant that is on is recorded with <paramref name="outcome"/>, the tests that have ended keep
        /// their results, and those that were still to come run in a later round.
        /// </summary>
        public void Stop(string outcome, string detail)
        {
            RunningMutant running = run.Running;
            string test = run.CurrentTest;
            // When no mutant of the round has caused it, the next round would be stopped too.
            bool isEditorBroken = running == null || !round.HasMutants;
            List<(string Test, MutantResultData Result)> ended = Ended().ToList();
            MutantResultData stopped = new MutantResultData
            {
                id = running?.MutantId ?? SearchRound.NoMutant, outcome = outcome, lastStartedTest = running?.TestName ?? "", detail = detail,
            };
            if (test != "")
            {
                ended.Add((test, stopped));
            }

            Record(ended);
            if (test == "" && running != null)
            {
                search.Learn(stopped);
                SearchProgress.Add(state, new[] { ("", stopped) });
            }

            NeedsNewEditor |= isEditorBroken;
        }

        // The cases of a test can share its name, and it has no result before all of them have ended.
        private IReadOnlyList<(string Test, MutantResultData Result)> Ended()
        {
            return results.ToList().Where(result => result.Result.total >= reach.CountOf(result.Test)).ToList();
        }

        private void Record(IReadOnlyList<(string Test, MutantResultData Result)> ended)
        {
            SearchProgress.Add(state, search.Record(round, ended));
            // After the results, because a check that failed before would have the test meet its mutant again.
            foreach (string test in ended.Where(result => result.Result.outcome == RunnerOutcome.RunsOnce).Select(result => result.Test))
            {
                search.LeaveOut(test, passes.MissedBy(test));
            }

            SearchProgress.AddFailedWithoutMutants(state, search.FailedWithoutMutants, search.IsEditorBroken);
            NeedsNewEditor = search.IsEditorBroken;
            EndRound();
        }

        private bool HasMutantForAll(string suiteName)
        {
            return round.MutantOfFixture(suiteName) != SearchRound.NoMutant;
        }

        private bool HasMutantOfItsOwn(string testName)
        {
            return round.HasMutants && round.Has(testName) && !HasMutantForAll(reach.FixtureOf(testName));
        }

        private void EndRound()
        {
            round = null;
            run = null;
            passes = null;
            results = null;
        }
    }
}
