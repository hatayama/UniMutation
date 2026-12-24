using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Chooses the mutant that a test meets next in a search for useless tests: the one that a check of the test is most likely
    /// to notice for the time it takes, as far as the results so far tell.
    /// </summary>
    internal sealed class MutantChoice
    {
        // After this many mutants a test goes on with those that the fewest tests reach. A test that shares a large setup with
        // others could spend all its tries there, and would look useless without ever meeting a mutant in the code that it is about.
        private const int SharedMutants = 50;

        // Before anything has run. They only decide the order of the first rounds.
        private const double FirstCheckChance = 0.1;
        private const double FirstHangChance = 0.1;

        // Measured on finished searches: a mutant fails the checks of most tests that reach it or of hardly any, and with hanging
        // that is even clearer.
        private const double OwnCheckWeight = 0.7;
        private const double OwnHangWeight = 0.2;

        // Every test with a hanging mutant costs the whole time of the guard, so one that may hang runs with one test per round.
        private const double RiskyHangChance = 0.1;

        // A mutant that is more likely to hang than not takes as long as dozens of others, and a test that hangs does not get to its
        // checks. So only a test that has met few others is tried with it.
        private const double LikelyHangChance = 0.5;
        private const int FewMutants = 10;

        private readonly IReadOnlyList<int> reachingTests;
        private readonly double guardSeconds;
        private readonly MutantChances checkFails;
        private readonly MutantChances hangs;

        // By mutant id.
        private readonly bool[] canRun;
        private readonly bool[] hasRun;

        // By mutant id, as they are in this round.
        private readonly double[] checkChance;
        private readonly double[] hangChance;
        private readonly HashSet<int> taken = new HashSet<int>();

        /// <param name="mutants">The mutants of the run.</param>
        /// <param name="runnable">The ids of those that can run.</param>
        /// <param name="reachingTests">By mutant id, how many tests reach it.</param>
        /// <param name="guardSeconds">How long a test takes with a mutant that hangs.</param>
        public MutantChoice(
            IReadOnlyCollection<MutantRecordData> mutants, IEnumerable<int> runnable, IReadOnlyList<int> reachingTests, double guardSeconds)
        {
            this.reachingTests = reachingTests;
            this.guardSeconds = guardSeconds;
            checkFails = new MutantChances(mutants, reachingTests, FirstCheckChance, OwnCheckWeight);
            hangs = new MutantChances(mutants, reachingTests, FirstHangChance, OwnHangWeight);
            canRun = new bool[reachingTests.Count];
            foreach (int id in runnable)
            {
                canRun[id] = true;
            }

            hasRun = new bool[reachingTests.Count];
            checkChance = new double[reachingTests.Count];
            hangChance = new double[reachingTests.Count];
        }

        /// <summary>
        /// Takes in how a mutant ended with some tests. One that had to be stopped is not chosen again.
        /// </summary>
        public void Learn(MutantResultData result)
        {
            hasRun[result.id] = true;
            if (!RunnerOutcome.IsComplete(result.outcome))
            {
                canRun[result.id] = false;
                hangs.Add(result.id, 1, 1);
                return;
            }

            int byCheck = DetectingTests.ByCheck(result).Count;
            int hung = result.outcome == RunnerOutcome.TimeoutGuard ? DetectingTests.Of(result).Count - byCheck : 0;
            checkFails.Add(result.id, result.total, byCheck);
            hangs.Add(result.id, result.total, hung);
        }

        /// <summary>
        /// Starts a round: the mutants that were given to a test in the last one are free again.
        /// </summary>
        public void StartRound()
        {
            taken.Clear();
            for (int id = 0; id < canRun.Length; id++)
            {
                if (canRun[id] && reachingTests[id] > 0)
                {
                    checkChance[id] = checkFails.Of(id);
                    hangChance[id] = hangs.Of(id);
                }
            }
        }

        /// <summary>
        /// Whether <paramref name="test"/> still has to meet <paramref name="mutantId"/>, one of those that it reaches.
        /// </summary>
        public bool IsOffered(SearchedTest test, int mutantId)
        {
            return canRun[mutantId] && !test.HasMet(mutantId) && (hangChance[mutantId] <= LikelyHangChance || test.MetCount < FewMutants);
        }

        /// <summary>
        /// The best of <paramref name="candidates"/> for <paramref name="test"/>, or <see cref="SearchRound.NoMutant"/> when none is
        /// free in this round.
        /// </summary>
        /// <param name="test">The test.</param>
        /// <param name="candidates">Mutants that it reaches.</param>
        /// <param name="hasMore">Whether the test still has to meet one of them, now or in a later round.</param>
        public int BestOrNone(SearchedTest test, int[] candidates, out bool hasMore)
        {
            hasMore = false;
            bool fewestTestsFirst = test.Tried >= SharedMutants;
            int best = SearchRound.NoMutant;
            double bestScore = 0;
            foreach (int id in candidates.Where(id => IsOffered(test, id)))
            {
                hasMore = true;
                if (taken.Contains(id))
                {
                    continue;
                }

                double score = checkChance[id] / SecondsOf(test, id);
                bool isFirst = best == SearchRound.NoMutant;
                int fewer = isFirst || !fewestTestsFirst ? 0 : reachingTests[best] - reachingTests[id];
                // The candidates are in the order of their ids, so the lowest one wins a tie and the order is the same every time.
                if (isFirst || fewer > 0 || (fewer == 0 && score > bestScore))
                {
                    best = id;
                    bestScore = score;
                }
            }

            return best;
        }

        /// <summary>
        /// Whether <paramref name="mutantId"/> may hang, so that only one test should have it in this round.
        /// </summary>
        public bool IsRisky(int mutantId)
        {
            return !hasRun[mutantId] || hangChance[mutantId] > RiskyHangChance;
        }

        /// <summary>
        /// Takes in that a test has <paramref name="mutantId"/> in this round.
        /// </summary>
        public void Take(int mutantId)
        {
            if (IsRisky(mutantId))
            {
                taken.Add(mutantId);
            }
        }

        /// <summary>
        /// How long <paramref name="test"/> is likely to take with <paramref name="mutantId"/>.
        /// </summary>
        public double SecondsOf(SearchedTest test, int mutantId)
        {
            return test.Seconds + hangChance[mutantId] * guardSeconds;
        }
    }
}
