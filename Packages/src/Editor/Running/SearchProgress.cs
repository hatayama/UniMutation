using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Keeps what a search for useless tests finds out in the saved state, and hands it to the search of the next Editor.
    /// </summary>
    internal static class SearchProgress
    {
        /// <summary>
        /// Adds results of single tests to <paramref name="state"/>.
        /// </summary>
        /// <param name="state">The saved state.</param>
        /// <param name="results">Each with the full name of the test, or with "" when the mutant did something wrong while no test ran.</param>
        public static void Add(SessionState state, IReadOnlyCollection<(string Test, MutantResultData Result)> results)
        {
            ILookup<string, int> positions = Positions(state);
            Dictionary<int, HashSet<int>> met = state.met.ToDictionary(entry => entry.test, entry => new HashSet<int>(entry.mutants));
            foreach ((string name, MutantResultData result) in results)
            {
                state.results.Add(result);
                bool isComplete = RunnerOutcome.IsComplete(result.outcome);
                if (!isComplete && !state.stopped.Contains(result.id))
                {
                    state.stopped.Add(result.id);
                }

                foreach (int position in positions[name])
                {
                    if (!met.TryGetValue(position, out HashSet<int> mutants))
                    {
                        mutants = new HashSet<int>();
                        met.Add(position, mutants);
                    }

                    // A test that a setup stopped would be stopped again, so it has met the mutant, but it has not been tried. One that has
                    // met the mutant before looks at it again, which is not another one.
                    if (mutants.Add(result.id) && MutantResults.HasRun(result))
                    {
                        state.tests[position].TakeTried();
                    }
                }
            }

            // Most tests are done after a few mutants, and the others need theirs only as long as they run.
            HashSet<string> left = new HashSet<string>(UselessTestSearch.TestsLeft(state.tests, state.results));
            state.met = met
                .Where(entry => left.Contains(state.tests[entry.Key].fullName))
                .Select(entry => new MetMutantsData { test = entry.Key, mutants = entry.Value.ToArray() })
                .ToList();
        }

        /// <summary>
        /// Takes in the tests that failed without a mutant.
        /// </summary>
        /// <param name="state">The saved state.</param>
        /// <param name="names">Full names of the tests.</param>
        /// <param name="isEditorBroken">Whether a mutant can have caused it. Otherwise the tests cannot run without the others, and they are
        /// left out.</param>
        public static void AddFailedWithoutMutants(SessionState state, IEnumerable<string> names, bool isEditorBroken)
        {
            ILookup<string, int> positions = Positions(state);
            List<int> failed = names.SelectMany(name => positions[name]).ToList();
            state.doubtful = isEditorBroken ? failed : new List<int>();
            foreach (int position in failed.Where(_ => !isEditorBroken))
            {
                state.tests[position].failedWithoutMutants = true;
            }
        }

        /// <summary>
        /// Hands everything that earlier Editors found out to <paramref name="search"/>.
        /// </summary>
        public static void Continue(UselessTestSearch search, SessionState state)
        {
            foreach (MutantResultData result in state.results)
            {
                search.Learn(result);
            }

            ILookup<string, int> unconfirmed = Unconfirmed(state.results);
            foreach (MetMutantsData met in state.met)
            {
                TestRecordData test = state.tests[met.test];
                search.Continue(test.fullName, test.tried, met.mutants, unconfirmed[test.fullName]);
            }

            search.RunAloneFirst(state.doubtful.Select(position => state.tests[position].fullName));
        }

        // By full name of the test, the mutants with which it ran only once, for a failure that another mutant can have caused.
        private static ILookup<string, int> Unconfirmed(IEnumerable<MutantResultData> results)
        {
            return results
                .Where(MutantResults.HasRun)
                .GroupBy(result => (Test: result.lastStartedTest, result.id))
                .Where(times => times.Count() == 1 && SearchedTest.IsUnconfirmed(times.First()))
                .ToLookup(times => times.Key.Test, times => times.Key.id);
        }

        private static ILookup<string, int> Positions(SessionState state)
        {
            return Enumerable.Range(0, state.tests.Count).ToLookup(position => state.tests[position].fullName);
        }
    }
}
