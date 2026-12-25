using System;
using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells how long the tests of a mutant may run before the run is cancelled: half again as long as they took without
    /// mutants, and a fixed time on top. A fixed time alone would either stop a big test suite or let a mutant of a few fast
    /// tests run for long.
    /// </summary>
    internal sealed class RunDeadline
    {
        /// <summary>
        /// How many times as long as without mutants the same tests may take. How much their time varies between two runs grows with it,
        /// so the slack does too.
        /// </summary>
        public const double Slack = 1.5;

        private readonly IReadOnlyDictionary<string, double> secondsOfTest;
        private readonly double allTests;
        private readonly double allowance;

        /// <param name="secondsOfTest">How long each test took without mutants, as <see cref="BaselineSeconds"/> measures it.</param>
        /// <param name="allowance">The seconds on top, above 0.</param>
        public RunDeadline(IReadOnlyDictionary<string, double> secondsOfTest, double allowance)
        {
            if (allowance <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(allowance), allowance, "The seconds on top have to be above 0.");
            }

            this.secondsOfTest = secondsOfTest;
            allTests = secondsOfTest.Values.Sum();
            this.allowance = allowance;
        }

        /// <summary>
        /// The seconds that the tests with these names may run. No names stands for all the tests that ran without mutants.
        /// </summary>
        /// <exception cref="ArgumentException">A name is not one of the tests that ran without mutants.</exception>
        public double SecondsFor(IReadOnlyCollection<string> names)
        {
            double took = names.Count == 0 ? allTests : names.Sum(SecondsOf);
            return took * Slack + allowance;
        }

        private double SecondsOf(string name)
        {
            if (!secondsOfTest.TryGetValue(name, out double seconds))
            {
                throw new ArgumentException("The test " + name + " did not run without mutants.", nameof(name));
            }

            return seconds;
        }
    }
}
