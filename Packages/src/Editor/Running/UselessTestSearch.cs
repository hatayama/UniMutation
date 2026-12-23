using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Chooses what to run next when a run only looks for useless tests. A test whose own check has failed once is not useless
    /// and is not run again, so each step takes the mutant that is likely to clear the most tests for the time it takes. A
    /// test is only left at the end when its checks have passed with every mutant it reaches, or with enough of them.
    /// </summary>
    internal sealed class UselessTestSearch
    {
        /// <summary>
        /// Number of mutants after which a test that passed with all of them is not tried with more. A test of a whole feature
        /// can reach thousands, and one that has not noticed this many is worth a look.
        /// </summary>
        public const int EnoughMutants = 100;

        /// <summary>
        /// Number of mutants after which a test goes on with those that the fewest tests reach. The mutants that many tests reach
        /// come first, because one of them can clear many tests at once. They are often in a common setup, though, and a test
        /// that met only those would look useless without ever meeting a mutant in the code that it is about.
        /// </summary>
        public const int SharedMutants = 50;

        // A mutant in code that every test passes, such as a common setup, may fail none of them. With slow tests that would
        // cost as much as running them all, so a step takes only as many as fit in a small part of that time, and the others
        // wait for a later one. The fixed part is for fast tests, where starting a run costs more than the tests in it.
        private const double StepPart = 0.02;
        private const double ShortestStepSeconds = 10;
        private const double StartSeconds = 1;

        // A hanging mutant takes as long as many tests, so it weighs as much as that many tests that passed.
        private const int StoppedWeight = 100;

        private readonly TestReach reach;
        private readonly IReadOnlyDictionary<int, MutantRecordData> mutants;
        private readonly FailureRates rates = new FailureRates();
        private readonly double stepSeconds;

        // The tests from the fastest to the slowest, and their positions there.
        private readonly string[] names;
        private readonly double[] seconds;
        private readonly Dictionary<string, int> positions;
        private readonly bool[] cleared;

        // By mutant id, the positions in ascending order of the tests that reach it and have not met it.
        private readonly List<int>[] waiting;

        // By mutant id, how many tests reach it.
        private readonly int[] reachingTests;

        // By position of a test that shared mutants have not cleared, the mutants that it goes on with; null for the others.
        private readonly HashSet<int>[] picked;

        /// <param name="reach">Which tests reach each mutant.</param>
        /// <param name="secondsByName">By full name of every test, how long it takes without mutants.</param>
        /// <param name="mutants">The mutants of the run.</param>
        public UselessTestSearch(
            TestReach reach, IReadOnlyDictionary<string, double> secondsByName, IEnumerable<MutantRecordData> mutants)
        {
            this.reach = reach;
            this.mutants = mutants.ToDictionary(mutant => mutant.id);
            names = reach.Names.OrderBy(name => secondsByName[name]).ThenBy(name => name, StringComparer.Ordinal).ToArray();
            seconds = names.Select(name => secondsByName[name]).ToArray();
            positions = names.Select((name, position) => (name, position)).ToDictionary(pair => pair.name, pair => pair.position);
            cleared = new bool[names.Length];
            stepSeconds = Math.Max(ShortestStepSeconds, seconds.Sum() * StepPart);
            waiting = Enumerable.Range(0, reach.MutantCount).Select(id => new List<int>()).ToArray();
            for (int position = 0; position < names.Length; position++)
            {
                foreach (int id in reach.MutantsOf(names[position]))
                {
                    waiting[id].Add(position);
                }
            }

            reachingTests = waiting.Select(tests => tests.Count).ToArray();
            picked = new HashSet<int>[names.Length];
        }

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
        /// The mutant of <paramref name="plan"/>, from <paramref name="start"/> on, to run next and the tests to run against
        /// it, or null when the tests that are left have met all of them.
        /// </summary>
        public SearchStep NextOrNull(IReadOnlyList<int> plan, int start)
        {
            // Some of the picked mutants may not be in the plan any more, because they were stopped. A test that has met the
            // others would then end before it was tried with enough, so it goes on with those that were not picked.
            return BestOrNull(plan, start, IsPicked) ?? BestOrNull(plan, start, (test, id) => true);
        }

        /// <summary>
        /// Takes in a step in which every test got a result: the tests named <paramref name="ran"/> have met
        /// <paramref name="mutantId"/>, and a check of those named <paramref name="detecting"/> failed.
        /// </summary>
        public void Record(int mutantId, IReadOnlyCollection<string> ran, IReadOnlyCollection<string> detecting)
        {
            Learn(mutantId, ran.Count, detecting.Count);
            SkipMet(mutantId, ran);
            Clear(detecting);
        }

        /// <summary>
        /// Learns from <paramref name="failed"/> of <paramref name="ran"/> tests failing with <paramref name="mutantId"/> how
        /// likely similar mutants are to fail a test.
        /// </summary>
        public void Learn(int mutantId, int ran, int failed)
        {
            rates.Add(mutants[mutantId], ran, failed);
        }

        /// <summary>
        /// Learns that <paramref name="mutantId"/> had to be stopped before every test got a result. It took long and cleared next
        /// to nothing, so similar mutants are put off.
        /// </summary>
        public void LearnStopped(int mutantId)
        {
            rates.Add(mutants[mutantId], StoppedWeight, 0);
        }

        /// <summary>
        /// Keeps the tests named <paramref name="met"/> from running against <paramref name="mutantId"/> again.
        /// </summary>
        public void SkipMet(int mutantId, IEnumerable<string> met)
        {
            HashSet<int> done = new HashSet<int>(met.Where(positions.ContainsKey).Select(name => positions[name]));
            waiting[mutantId].RemoveAll(done.Contains);
        }

        /// <summary>
        /// Takes in how many mutants each of the <paramref name="tests"/> has been tried with so far.
        /// </summary>
        public void Limit(IEnumerable<TestRecordData> tests)
        {
            foreach (TestRecordData test in tests.Where(test => test.tried >= SharedMutants && positions.ContainsKey(test.fullName)))
            {
                int position = positions[test.fullName];
                if (test.tried >= EnoughMutants)
                {
                    cleared[position] = true;
                }
                else if (!cleared[position] && picked[position] == null)
                {
                    picked[position] = MutantsOfTheFewestTests(position, EnoughMutants - test.tried);
                }
            }
        }

        /// <summary>
        /// Stops using the tests named <paramref name="done"/>.
        /// </summary>
        public void Clear(IEnumerable<string> done)
        {
            foreach (string name in done.Where(positions.ContainsKey))
            {
                cleared[positions[name]] = true;
            }
        }

        /// <summary>
        /// The name that takes the least time of <paramref name="candidates"/>, or none when there are none.
        /// </summary>
        public IEnumerable<string> FastestOf(IEnumerable<string> candidates)
        {
            return candidates.Where(positions.ContainsKey).OrderBy(name => positions[name]).Take(1);
        }

        /// <summary>
        /// Whether a test is left that reaches <paramref name="mutantId"/> and has not met it.
        /// </summary>
        public bool HasWaiting(int mutantId)
        {
            return waiting[mutantId].Any(test => !cleared[test]);
        }

        private bool IsPicked(int test, int id)
        {
            return picked[test] == null || picked[test].Contains(id);
        }

        private SearchStep BestOrNull(IReadOnlyList<int> plan, int start, Func<int, int, bool> isOffered)
        {
            int best = -1;
            List<int> bestTests = null;
            int bestCount = 0;
            double bestScore = 0;
            for (int position = start; position < plan.Count; position++)
            {
                int id = plan[position];
                waiting[id].RemoveAll(test => cleared[test]);
                List<int> tests = waiting[id].Where(test => isOffered(test, id)).ToList();
                if (tests.Count == 0)
                {
                    continue;
                }

                int count = CountThatFit(tests, out double duration);
                double score = rates.Estimate(mutants[id]) * count / (duration + StartSeconds);
                // The lower id only makes the order the same every time.
                if (best < 0 || score > bestScore || (score == bestScore && id < plan[best]))
                {
                    best = position;
                    bestTests = tests;
                    bestCount = count;
                    bestScore = score;
                }
            }

            if (best < 0)
            {
                return null;
            }

            IEnumerable<string> chosen = bestTests.Take(bestCount).Select(test => names[test]);
            return new SearchStep(best, reach.SelectAmong(chosen, plan[best]));
        }

        private HashSet<int> MutantsOfTheFewestTests(int position, int count)
        {
            IEnumerable<int> notMet = Enumerable.Range(0, waiting.Length).Where(id => waiting[id].BinarySearch(position) >= 0);
            return new HashSet<int>(notMet.OrderBy(id => reachingTests[id]).ThenBy(id => id).Take(count));
        }

        // The fastest first, since each of them counts as much as a slow one. At least one, however long it takes.
        private int CountThatFit(List<int> tests, out double duration)
        {
            duration = seconds[tests[0]];
            int count = 1;
            while (count < tests.Count && duration + seconds[tests[count]] <= stepSeconds)
            {
                duration += seconds[tests[count]];
                count++;
            }

            return count;
        }
    }
}
