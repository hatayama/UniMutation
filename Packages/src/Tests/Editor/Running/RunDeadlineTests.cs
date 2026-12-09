using System;
using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class RunDeadlineTests
    {
        private const double Allowance = 20;

        /// <summary>
        /// The tests of a mutant may take half again as long as they took without mutants, and the allowance on top. A fixed
        /// limit would either stop a big test suite or let a mutant of a few fast tests run for long.
        /// </summary>
        [Test]
        public void SecondsFor_TheTestsThatRun_HalfAgainTheirTimeAndTheAllowance()
        {
            RunDeadline deadline = new RunDeadline(Seconds(("A", 10), ("B", 100), ("C", 1000)), Allowance);

            Assert.That(deadline.SecondsFor(new[] { "A", "B" }), Is.EqualTo(185));
        }

        /// <summary>
        /// No names runs all the tests, so all of their time counts.
        /// </summary>
        [Test]
        public void SecondsFor_NoNames_AllTheTests()
        {
            RunDeadline deadline = new RunDeadline(Seconds(("A", 10), ("B", 30)), Allowance);

            Assert.That(deadline.SecondsFor(Array.Empty<string>()), Is.EqualTo(80));
        }

        /// <summary>
        /// A test that did not run without mutants has no time to compare with; taking it for an instant one would cut its
        /// mutants short and count them as detected.
        /// </summary>
        [Test]
        public void SecondsFor_ATestThatDidNotRunWithoutMutants_Throws()
        {
            RunDeadline deadline = new RunDeadline(Seconds(("A", 10)), Allowance);

            Assert.Throws<ArgumentException>(() => deadline.SecondsFor(new[] { "A", "Unknown" }));
        }

        /// <summary>
        /// Without an allowance, a mutant of tests that took no measurable time would be cancelled as soon as it starts.
        /// </summary>
        [TestCase(0)]
        [TestCase(-1)]
        public void Constructor_NoAllowance_Throws(double allowance)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RunDeadline(Seconds(("A", 10)), allowance));
        }

        private static Dictionary<string, double> Seconds(params (string Name, double Seconds)[] tests)
        {
            Dictionary<string, double> seconds = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach ((string name, double value) in tests)
            {
                seconds.Add(name, value);
            }

            return seconds;
        }
    }
}
