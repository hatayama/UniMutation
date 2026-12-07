using System.Collections.Generic;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Estimates how likely a test is to fail with a mutant that it reaches, from the mutants of the same file and of the same
    /// kind that have run.
    /// </summary>
    internal sealed class FailureRates
    {
        // As many tests as the first guess counts for. With none, one test would decide about a whole file.
        private const double GuessWeight = 10;
        private const double FirstGuess = 0.5;

        private readonly Dictionary<string, Tally> byFile = new Dictionary<string, Tally>();
        private readonly Dictionary<string, Tally> byMutator = new Dictionary<string, Tally>();

        public void Add(MutantRecordData mutant, int ran, int failed)
        {
            TallyOf(byFile, mutant.relativePath).Add(ran, failed);
            TallyOf(byMutator, mutant.mutatorName).Add(ran, failed);
        }

        /// <summary>
        /// The part of the tests, between 0 and 1, that can be expected to fail with <paramref name="mutant"/>.
        /// </summary>
        public double Estimate(MutantRecordData mutant)
        {
            double guess = TallyOf(byMutator, mutant.mutatorName).Rate(FirstGuess);
            return TallyOf(byFile, mutant.relativePath).Rate(guess);
        }

        private static Tally TallyOf(Dictionary<string, Tally> tallies, string key)
        {
            if (!tallies.TryGetValue(key, out Tally tally))
            {
                tally = new Tally();
                tallies.Add(key, tally);
            }

            return tally;
        }

        private sealed class Tally
        {
            private int ran;
            private int failed;

            public void Add(int moreRan, int moreFailed)
            {
                ran += moreRan;
                failed += moreFailed;
            }

            public double Rate(double guess)
            {
                return (failed + guess * GuessWeight) / (ran + GuessWeight);
            }
        }
    }
}
