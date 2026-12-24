using System;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace UniMutationSample.Tests
{
    /// <summary>
    /// The UniMutation end-to-end tests set the variable to make the step before the tests throw, which stops the test
    /// framework before any test runs: with <c>mutant</c> when the code under test is wrong, and with <c>leftover</c> once the
    /// test has run twice in the Editor, like something that an earlier run left behind.
    /// </summary>
    public class SamplePrebuildTests : IPrebuildSetup
    {
        private const string FailVariable = "UNIMUTATION_SAMPLE_PREBUILD";

        private static int runs;

        public void Setup()
        {
            string mode = Environment.GetEnvironmentVariable(FailVariable);
            if (mode == "mutant" && !SampleMath.IsAdult(30))
            {
                throw new InvalidOperationException("the code under test is wrong");
            }

            if (mode == "leftover" && runs >= 2)
            {
                throw new InvalidOperationException("an earlier run left something behind");
            }
        }

        /// <summary>
        /// IsAdult is true far above the boundary.
        /// </summary>
        [Test]
        public void IsAdult_30_IsTrue()
        {
            runs++;

            Assert.That(SampleMath.IsAdult(30), Is.True);
        }
    }
}
