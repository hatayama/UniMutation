using System;
using System.Collections.Generic;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells when the guards in the mutated code fire: when a test, or what runs between two tests, takes longer than it took
    /// without mutants by more than the guard's time. The guards are off while there is no mutant, so a slow test does not show
    /// there, and with a fixed limit every mutant it passes would look detected.
    /// </summary>
    /// <remarks>
    /// All times are in the same unit, such as that of <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/>. Each method is
    /// told the time now and returns the next deadline.
    /// </remarks>
    internal sealed class GuardDeadline
    {
        private readonly long guard;
        private readonly Dictionary<string, long> longestOfTest = new Dictionary<string, long>(StringComparer.Ordinal);
        private long longestBetweenTests;
        private bool hasNoMutant;
        private string currentTest = "";
        private long since;

        /// <param name="guard">How much longer than without mutants a test may take.</param>
        public GuardDeadline(long guard)
        {
            if (guard <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(guard), guard, "The guard's time has to be above 0.");
            }

            this.guard = guard;
        }

        /// <summary>
        /// How long what runs now, a test or what is between two tests, took without mutants at most.
        /// </summary>
        public long LongestWithoutMutant { get; private set; }

        /// <param name="withoutMutant">The run measures how long everything takes. What an earlier one has measured no longer counts.</param>
        public long RunStarted(long now, bool withoutMutant)
        {
            if (withoutMutant)
            {
                longestOfTest.Clear();
                longestBetweenTests = 0;
            }

            hasNoMutant = withoutMutant;
            since = now;
            return BetweenTests(now);
        }

        /// <summary>A fixture, or a group of them, starts or ends.</summary>
        public long SuiteChanged(long now)
        {
            EndBetweenTests(now);
            return BetweenTests(now);
        }

        public long TestStarted(string fullName, long now)
        {
            EndBetweenTests(now);
            currentTest = fullName;
            LongestWithoutMutant = LongestOf(fullName);
            return now + LongestWithoutMutant + guard;
        }

        public long TestFinished(long now)
        {
            if (hasNoMutant)
            {
                longestOfTest[currentTest] = Math.Max(LongestOf(currentTest), now - since);
            }

            since = now;
            return BetweenTests(now);
        }

        private long LongestOf(string test)
        {
            return longestOfTest.TryGetValue(test, out long longest) ? longest : 0;
        }

        private long BetweenTests(long now)
        {
            LongestWithoutMutant = longestBetweenTests;
            return now + LongestWithoutMutant + guard;
        }

        private void EndBetweenTests(long now)
        {
            if (hasNoMutant)
            {
                longestBetweenTests = Math.Max(longestBetweenTests, now - since);
            }

            since = now;
        }
    }
}
