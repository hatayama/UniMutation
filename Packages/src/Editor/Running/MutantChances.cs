using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Estimates how likely something is to happen when a test runs with a mutant, such as that a check of the test fails, from
    /// the other tests that ran with it and from the mutants like it.
    /// </summary>
    internal sealed class MutantChances
    {
        // As many mutants as a guess counts for. With none, one mutant would decide about all that are like it.
        private const double GuessWeight = 5;

        private readonly double firstGuess;
        private readonly double ownWeight;

        // By mutant id, how many tests ran with it and to how many of them it happened.
        private readonly int[] ran;
        private readonly int[] happened;

        // By mutant id, the tallies of the mutants like it, from the loosest likeness to the closest; null without a mutant.
        private readonly Tally[][] alike;

        /// <param name="mutants">The mutants of the run.</param>
        /// <param name="reachingTests">By mutant id, how many tests reach it.</param>
        /// <param name="firstGuess">The chance to assume, between 0 and 1, while nothing has run.</param>
        /// <param name="ownWeight">As many tests as the mutants like it count for once a mutant has run itself. The more a mutant
        /// does the same to all the tests, the lower.</param>
        public MutantChances(IEnumerable<MutantRecordData> mutants, IReadOnlyList<int> reachingTests, double firstGuess, double ownWeight)
        {
            this.firstGuess = firstGuess;
            this.ownWeight = ownWeight;
            ran = new int[reachingTests.Count];
            happened = new int[reachingTests.Count];
            alike = new Tally[reachingTests.Count][];
            Dictionary<string, Tally> tallies = new Dictionary<string, Tally>(StringComparer.Ordinal);
            foreach (MutantRecordData mutant in mutants)
            {
                alike[mutant.id] = LikenessesOf(mutant, reachingTests[mutant.id]).Select(likeness => TallyOf(tallies, likeness)).ToArray();
            }
        }

        /// <summary>
        /// Takes in that <paramref name="tests"/> more tests ran with <paramref name="mutantId"/>, and that it happened to
        /// <paramref name="times"/> of them.
        /// </summary>
        public void Add(int mutantId, int tests, int times)
        {
            bool isFirst = ran[mutantId] == 0;
            double before = isFirst ? 0 : (double)happened[mutantId] / ran[mutantId];
            ran[mutantId] += tests;
            happened[mutantId] += times;
            double change = (double)happened[mutantId] / ran[mutantId] - before;
            foreach (Tally tally in alike[mutantId])
            {
                tally.Add(isFirst ? 1 : 0, change);
            }
        }

        /// <summary>
        /// How likely it is to happen to a test that runs with <paramref name="mutantId"/>, from 0 to 1.
        /// </summary>
        public double Of(int mutantId)
        {
            double chance = firstGuess;
            foreach (Tally tally in alike[mutantId])
            {
                chance = tally.Share(chance);
            }

            return (happened[mutantId] + chance * ownWeight) / (ran[mutantId] + ownWeight);
        }

        // The kind of code comes first, because it tells the most: hardly any check notices a changed precondition, and many
        // notice an emptied method. The fewer tests reach a mutant, the more likely it is in the code that one of them is about.
        private static IEnumerable<string> LikenessesOf(MutantRecordData mutant, int reachingTests)
        {
            yield return mutant.kind;
            yield return mutant.kind + "|" + mutant.mutatorName;
            yield return mutant.kind + "|" + mutant.mutatorName + "|" + (int)Math.Log(Math.Max(1, reachingTests), 2);
            yield return mutant.kind + "|" + mutant.relativePath;
        }

        private static Tally TallyOf(Dictionary<string, Tally> tallies, string likeness)
        {
            if (!tallies.TryGetValue(likeness, out Tally tally))
            {
                tally = new Tally();
                tallies.Add(likeness, tally);
            }

            return tally;
        }

        private sealed class Tally
        {
            private int mutants;
            private double shares;

            public void Add(int newMutants, double share)
            {
                mutants += newMutants;
                shares += share;
            }

            public double Share(double guess)
            {
                return (shares + guess * GuessWeight) / (mutants + GuessWeight);
            }
        }
    }
}
