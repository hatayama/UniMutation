using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Chooses what to run next when a run only looks for useless tests. In each round every test that is left runs with a mutant
    /// of its own. A test whose own check has failed is not useless and does not run again, so a test is only left at the end
    /// when its checks have passed with every mutant it reaches, or with enough of them.
    /// </summary>
    internal sealed class UselessTestSearch
    {
        /// <summary>
        /// Number of mutants after which a test that passed with all of them is not tried with more. A test of a whole feature
        /// can reach thousands, and one that has not noticed this many is worth a look.
        /// </summary>
        public const int EnoughMutants = 100;

        // What a round finds out is lost when the Editor freezes in it, while each round costs the start of the test framework.
        private const double RoundSeconds = 60;

        private readonly Dictionary<string, SearchedTest> tests;
        private readonly MutantChoice choice;
        private readonly List<string> runAloneFirst = new List<string>();
        private int rounds;
        private int recorded;

        /// <param name="reach">Which tests reach each mutant.</param>
        /// <param name="secondsByName">By full name of every test, how long it takes without mutants.</param>
        /// <param name="mutants">The mutants of the run.</param>
        /// <param name="runnable">The ids of those that can run.</param>
        /// <param name="guardSeconds">How long a test takes with a mutant that hangs.</param>
        public UselessTestSearch(
            TestReach reach,
            IReadOnlyDictionary<string, double> secondsByName,
            IReadOnlyCollection<MutantRecordData> mutants,
            IReadOnlyCollection<int> runnable,
            double guardSeconds)
        {
            HashSet<int> canRun = new HashSet<int>(runnable);
            int[] reachingTests = new int[reach.MutantCount];
            tests = new Dictionary<string, SearchedTest>();
            foreach (string name in reach.Names.OrderBy(name => name, StringComparer.Ordinal))
            {
                int[] around = reach.MutantsAround(name).Where(canRun.Contains).ToArray();
                int[] own = reach.MutantsOf(name).Where(canRun.Contains).Except(around).ToArray();
                tests.Add(name, new SearchedTest(name, reach.FixtureOf(name), secondsByName[name], own, around));
                foreach (int id in own.Concat(around))
                {
                    reachingTests[id] += 1;
                }
            }

            choice = new MutantChoice(mutants, runnable, reachingTests, guardSeconds);
        }

        /// <summary>
        /// Whether tests failed without a mutant after others had run, although they passed before the first one. Nothing that this
        /// Editor runs from now on counts, so the search has to go on in a new one.
        /// </summary>
        public bool IsEditorBroken { get; private set; }

        /// <summary>Full names of the tests that failed in the last round, when it was one without mutants.</summary>
        public IReadOnlyList<string> FailedWithoutMutants { get; private set; } = Array.Empty<string>();

        /// <summary>
        /// The full names of the <paramref name="tests"/> that a search with these <paramref name="results"/> still has to run,
        /// once each.
        /// </summary>
        public static string[] TestsLeft(IEnumerable<TestRecordData> tests, IEnumerable<MutantResultData> results)
        {
            HashSet<string> useful = new HashSet<string>(results.SelectMany(DetectingTests.ByCheck));
            return tests
                .Where(test => !test.failedWithoutMutants && test.reached > 0 && test.tried < EnoughMutants && !useful.Contains(test.fullName))
                .Select(test => test.fullName)
                .Distinct()
                .ToArray();
        }

        /// <summary>
        /// Takes in what earlier launches of the Editor found out about the test named <paramref name="name"/>: how many mutants it was
        /// tried with, and which it does not have to meet again.
        /// </summary>
        public void Continue(string name, int tried, IEnumerable<int> met)
        {
            if (tests.TryGetValue(name, out SearchedTest test))
            {
                test.Continue(tried, met);
            }
        }

        /// <summary>
        /// Has the tests with these names run without mutants before anything else, because they failed so at the end of the last Editor.
        /// One that fails here too, where no mutant can have left anything behind, needs other tests to run before it. It is left out,
        /// or the search would go on in one new Editor after another.
        /// </summary>
        public void RunAloneFirst(IEnumerable<string> names)
        {
            runAloneFirst.AddRange(names.Where(tests.ContainsKey).Distinct());
        }

        /// <summary>
        /// Takes in how a mutant ended with some tests, to choose better among the others. One that had to be stopped does not run again.
        /// </summary>
        public void Learn(MutantResultData result)
        {
            choice.Learn(result);
            if (RunnerOutcome.IsComplete(result.outcome))
            {
                return;
            }

            foreach (SearchedTest test in tests.Values)
            {
                test.Forget(result.id);
            }
        }

        /// <summary>
        /// The next round, or null when no test is left to run.
        /// </summary>
        public SearchRound NextOrNull()
        {
            rounds += 1;
            if (runAloneFirst.Count > 0)
            {
                return SearchRound.WithoutMutants(runAloneFirst.ToDictionary(name => name, _ => SearchRound.NoMutant));
            }

            // The tests that found no room in the last rounds come first.
            List<SearchedTest> open = tests.Values.Where(test => !test.IsDone).OrderBy(test => test.LastRound).ToList();
            // Right after the round with the failures, so that a mutant that left something behind spoils no other round. Those that
            // could still wait join in, because the time goes to the start of the framework and not to them.
            SearchRound withMutants = open.Any(test => test.HasToPass) ? null : WithMutantsOrNull(open);
            return withMutants ?? WithoutMutantsOrNull(open.Where(test => test.HasFailures));
        }

        /// <summary>
        /// Takes in how the tests of a round ended.
        /// </summary>
        /// <param name="round">The round that ran.</param>
        /// <param name="results">The results of its tests in the order they ran, by the full name of the test. Each is the result of that
        /// test alone, and <see cref="RunnerOutcome.Survived"/> when it passed, also in a round without mutants.</param>
        /// <param name="isComplete">Whether the round ran to its end, so that a test without a result cannot run by its name.</param>
        /// <returns>The results that count from now on, by the full name of the test.</returns>
        public IReadOnlyList<(string Test, MutantResultData Result)> Record(
            SearchRound round, IReadOnlyList<(string Test, MutantResultData Result)> results, bool isComplete)
        {
            if (isComplete)
            {
                foreach (string name in round.Tests.Except(results.Select(result => result.Test)))
                {
                    tests[name].Finish();
                }
            }

            return round.HasMutants ? RecordWithMutants(results) : RecordWithoutMutants(results);
        }

        private List<(string Test, MutantResultData Result)> RecordWithMutants(IEnumerable<(string Test, MutantResultData Result)> results)
        {
            FailedWithoutMutants = Array.Empty<string>();
            List<(string Test, MutantResultData Result)> settled = new List<(string Test, MutantResultData Result)>();
            foreach ((string name, MutantResultData result) in results)
            {
                recorded += 1;
                settled.AddRange(tests[name].TakeIn(result, recorded).Select(counted => (name, counted)));
                Learn(result);
            }

            return settled;
        }

        private List<(string Test, MutantResultData Result)> RecordWithoutMutants(
            IReadOnlyList<(string Test, MutantResultData Result)> results)
        {
            FailedWithoutMutants = results.Where(result => result.Result.outcome != RunnerOutcome.Survived).Select(result => result.Test).ToList();
            List<(string Test, MutantResultData Result)> settled = results
                .Where(result => result.Result.outcome == RunnerOutcome.Survived)
                .SelectMany(result => tests[result.Test].TakeInPass().Select(counted => (result.Test, counted)))
                .ToList();
            if (runAloneFirst.Count > 0)
            {
                runAloneFirst.Clear();
                FailedWithoutMutants.ToList().ForEach(name => tests[name].Finish());
                return settled;
            }

            if (FailedWithoutMutants.Count == 0)
            {
                return settled;
            }

            // Nothing tells for sure which mutant left the bad state behind, but the first failure that it can have caused is the closest
            // to it. The mutant of that failure does not run again, so the search gets further even when it was another one.
            IsEditorBroken = true;
            SearchedTest first = FailedWithoutMutants.Select(name => tests[name]).OrderBy(test => test.FailingSince).First();
            settled.Add((first.Name, new MutantResultData
            {
                id = first.FirstToFail,
                outcome = RunnerOutcome.RuntimeError,
                detail = "tests that failed with it also fail without it afterwards",
            }));
            return settled;
        }

        private SearchRound WithoutMutantsOrNull(IEnumerable<SearchedTest> failed)
        {
            Dictionary<string, int> chosen = new Dictionary<string, int>();
            double seconds = 0;
            foreach (SearchedTest test in failed)
            {
                if (seconds >= RoundSeconds)
                {
                    break;
                }

                test.LastRound = rounds;
                seconds += test.Seconds;
                chosen.Add(test.Name, test.FirstToFail);
            }

            return chosen.Count == 0 ? null : SearchRound.WithoutMutants(chosen);
        }

        private SearchRound WithMutantsOrNull(IEnumerable<SearchedTest> open)
        {
            choice.StartRound();
            Dictionary<string, int> chosen = new Dictionary<string, int>();
            Dictionary<string, int> mutantOfFixture = new Dictionary<string, int>();
            double seconds = 0;
            foreach (IGrouping<string, SearchedTest> fixture in open.GroupBy(test => test.Fixture))
            {
                foreach ((SearchedTest test, int id) in ChooseFor(fixture, out int mutantAround))
                {
                    if (seconds >= RoundSeconds)
                    {
                        return SearchRound.WithMutants(chosen, mutantOfFixture);
                    }

                    test.LastRound = rounds;
                    seconds += choice.SecondsOf(test, id);
                    chosen.Add(test.Name, id);
                    mutantOfFixture[fixture.Key] = mutantAround;
                }
            }

            return chosen.Count == 0 ? null : SearchRound.WithMutants(chosen, mutantOfFixture);
        }

        // The tests of a fixture that run in this round and their mutants. The one-time setup of the fixture runs once for all of them,
        // so the tests that meet a mutant of the setup and those that meet one of their own take turns.
        private IReadOnlyList<(SearchedTest Test, int Id)> ChooseFor(IEnumerable<SearchedTest> members, out int mutantAround)
        {
            List<(SearchedTest Test, int Id)> alone = new List<(SearchedTest Test, int Id)>();
            List<SearchedTest> together = new List<SearchedTest>();
            // Those with the fewest mutants choose first, because the others are more likely to find another one.
            foreach (SearchedTest test in members.OrderBy(test => test.LastRound).ThenBy(test => test.Own.Length))
            {
                int id = NextOwnOrNone(test, out bool waitsForOwn);
                if (id != SearchRound.NoMutant)
                {
                    choice.Take(id);
                    alone.Add((test, id));
                }
                else if (!waitsForOwn && WaitsForFixture(test))
                {
                    together.Add(test);
                }
                else if (!waitsForOwn && !test.HasFailures)
                {
                    test.Finish();
                }
            }

            IReadOnlyList<(SearchedTest Test, int Id)> withFixture =
                together.Count > alone.Count ? ChooseTogether(together) : Array.Empty<(SearchedTest Test, int Id)>();
            mutantAround = withFixture.Count > 0 ? withFixture[0].Id : SearchRound.NoMutant;
            return withFixture.Count > 0 ? withFixture : alone;
        }

        // The mutant that only the test itself reaches and that it meets now.
        private int NextOwnOrNone(SearchedTest test, out bool waitsForOwn)
        {
            waitsForOwn = false;
            if (test.Doubted != SearchRound.NoMutant)
            {
                return test.Around.Contains(test.Doubted) ? SearchRound.NoMutant : test.Doubted;
            }

            return test.HasTriedEnough ? SearchRound.NoMutant : choice.BestOrNone(test, test.Own, out waitsForOwn);
        }

        private bool WaitsForFixture(SearchedTest test)
        {
            return test.Doubted != SearchRound.NoMutant || (!test.HasTriedEnough && test.Around.Any(id => choice.IsOffered(test, id)));
        }

        // The tests of a fixture that meet the same mutant of its one-time setup.
        private IReadOnlyList<(SearchedTest Test, int Id)> ChooseTogether(IReadOnlyList<SearchedTest> waiting)
        {
            SearchedTest first = waiting.FirstOrDefault(test => test.Doubted != SearchRound.NoMutant) ?? waiting[0];
            int id = first.Doubted != SearchRound.NoMutant ? first.Doubted : choice.BestOrNone(first, first.Around, out bool _);
            if (id == SearchRound.NoMutant)
            {
                return Array.Empty<(SearchedTest Test, int Id)>();
            }

            bool isRisky = choice.IsRisky(id);
            choice.Take(id);
            return waiting.Where(test => test == first || (!isRisky && MeetsTogether(test, id))).Select(test => (test, id)).ToList();
        }

        private bool MeetsTogether(SearchedTest test, int id)
        {
            return test.Doubted == SearchRound.NoMutant ? test.Around.Contains(id) && choice.IsOffered(test, id) : test.Doubted == id;
        }
    }
}
