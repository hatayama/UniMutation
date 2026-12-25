using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// What a search for useless tests knows about one test, and when a result of it counts. The tests before it ran with other
    /// mutants and can have left something behind that fails it. So a failure only counts once the test has passed again, and a
    /// check of the test has to fail with the same mutant twice, with a pass without it between, before the test is taken for
    /// useful.
    /// </summary>
    internal sealed class SearchedTest
    {
        // After this many failures in a row the test has to pass without a mutant. Fewer would spend more on tests that many mutants
        // fail, and more would waste more mutants on a test that fails with any of them.
        private const int FailuresInARow = 3;

        // By mutant id, those that the test has a result with, also one that does not count yet.
        private readonly HashSet<int> met = new HashSet<int>();

        // The results since the test last passed: it failed with these mutants, or had to be stopped.
        private readonly List<MutantResultData> failures = new List<MutantResultData>();

        /// <param name="name">Full name of the test.</param>
        /// <param name="fixture">Full name of the suite of its fixture.</param>
        /// <param name="seconds">How long it takes without mutants.</param>
        /// <param name="own">The mutants that only the test itself reaches, in ascending order.</param>
        /// <param name="around">The mutants that a setup or teardown around the tests of its fixture reaches, in ascending order.</param>
        public SearchedTest(string name, string fixture, double seconds, int[] own, int[] around)
        {
            Name = name;
            Fixture = fixture;
            Seconds = seconds;
            Own = own;
            Around = around;
        }

        public string Name { get; }

        public string Fixture { get; }

        public double Seconds { get; }

        public int[] Own { get; }

        public int[] Around { get; }

        /// <summary>Whether the test does not run again.</summary>
        public bool IsDone { get; private set; }

        /// <summary>The number of the last round that the test was in, or 0.</summary>
        public int LastRound { get; set; }

        /// <summary>How many mutants the test ran with.</summary>
        public int Tried { get; private set; }

        /// <summary>How many mutants the test does not have to meet again, also those with which a setup stopped it.</summary>
        public int MetCount => met.Count;

        /// <summary>
        /// Whether the test needs no more mutants. One whose setup fails with a mutant has not been tried with it, but it comes to an end
        /// after twice as many, or it would keep the search going through a large setup.
        /// </summary>
        public bool HasTriedEnough => Tried >= UselessTestSearch.EnoughMutants || MetCount >= 2 * UselessTestSearch.EnoughMutants;

        /// <summary>Whether the test has failed, or had to be stopped, since it last passed.</summary>
        public bool HasFailures => failures.Count > 0;

        /// <summary>
        /// Whether the test has to pass without a mutant before it meets another one. A test that had to be stopped has to do so at once:
        /// if an earlier mutant is the cause, every other one would be stopped with it too, and none of them would come back.
        /// </summary>
        public bool HasToPass => failures.Count >= FailuresInARow || failures.Any(failure => IsByCheck(failure) || WasStopped(failure));

        /// <summary>
        /// The mutant with which the test failed first since it last passed, or <see cref="SearchRound.NoMutant"/>. When the test also fails
        /// without a mutant, this one is the closest to the cause.
        /// </summary>
        public int FirstToFail => HasFailures ? failures[0].id : SearchRound.NoMutant;

        /// <summary>When that failure happened, as given to <see cref="TakeIn"/>.</summary>
        public int FailingSince { get; private set; }

        /// <summary>
        /// The mutant that the test has to run with again next, because a check failed with it and the test has passed since, or
        /// <see cref="SearchRound.NoMutant"/>.
        /// </summary>
        public int Doubted { get; private set; } = SearchRound.NoMutant;

        public bool HasMet(int mutantId)
        {
            return met.Contains(mutantId);
        }

        /// <summary>
        /// Takes in what earlier launches of the Editor found out.
        /// </summary>
        public void Continue(int triedBefore, IEnumerable<int> metBefore)
        {
            Tried = triedBefore;
            met.UnionWith(metBefore);
        }

        /// <summary>
        /// Takes in how the test ended with a mutant.
        /// </summary>
        /// <param name="result">The result of the test alone.</param>
        /// <param name="order">A number that grows with each result of the search.</param>
        /// <returns>The results that count from now on, in the order they came.</returns>
        public IReadOnlyList<MutantResultData> TakeIn(MutantResultData result, int order)
        {
            bool isComplete = RunnerOutcome.IsComplete(result.outcome);
            if (met.Add(result.id) && isComplete && result.stoppedBySetUp == 0)
            {
                Tried += 1;
            }

            bool isRepeated = Doubted == result.id;
            Forget(result.id);
            if (isRepeated && IsByCheck(result))
            {
                IsDone = true;
                return new[] { result };
            }

            if (result.outcome == RunnerOutcome.Survived)
            {
                return TakeFailures().Append(result).ToArray();
            }

            FailingSince = HasFailures ? FailingSince : order;
            failures.Add(result);
            // A mutant that had to be stopped does not come back, so there is nothing to compare its result with.
            return isComplete ? Array.Empty<MutantResultData>() : new[] { result };
        }

        /// <summary>
        /// Takes in that the test passed without a mutant.
        /// </summary>
        /// <returns>The results that count from now on, in the order they came.</returns>
        public IReadOnlyList<MutantResultData> TakeInPass()
        {
            MutantResultData byCheck = failures.Find(IsByCheck);
            Doubted = byCheck?.id ?? Doubted;
            return TakeFailures().Where(failure => failure != byCheck).ToArray();
        }

        /// <summary>
        /// Takes in that <paramref name="mutantId"/> does not run again, so that the test does not wait for it.
        /// </summary>
        public void Forget(int mutantId)
        {
            if (Doubted == mutantId)
            {
                Doubted = SearchRound.NoMutant;
            }
        }

        /// <summary>
        /// Leaves the test as it is: it does not run again.
        /// </summary>
        public void Finish()
        {
            IsDone = true;
        }

        // Returns the failures that have not counted yet.
        private MutantResultData[] TakeFailures()
        {
            MutantResultData[] taken = failures.Where(failure => !WasStopped(failure)).ToArray();
            failures.Clear();
            return taken;
        }

        private static bool WasStopped(MutantResultData result)
        {
            return !RunnerOutcome.IsComplete(result.outcome);
        }

        private static bool IsByCheck(MutantResultData result)
        {
            return DetectingTests.ByCheck(result).Count > 0;
        }
    }
}
