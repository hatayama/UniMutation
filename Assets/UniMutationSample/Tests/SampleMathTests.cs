using System;
using System.Threading;
using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleMathTests
    {
        /// <summary>
        /// Add returns the sum of its operands.
        /// </summary>
        [Test]
        public void Add_ReturnsSum()
        {
            Assert.That(SampleMath.Add(2, 3), Is.EqualTo(5));
        }

        /// <summary>
        /// Add returns the sum of its operands. The E2E tests set the variable to have a test that fails without mutants.
        /// </summary>
        [Test]
        public void Add_FailsOnRequest()
        {
            bool failing = Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_FAIL") == "1";

            Assert.That(SampleMath.Add(4, 5), Is.EqualTo(failing ? 0 : 9));
        }

        /// <summary>
        /// Runs Add and checks nothing, so it passes whatever Add returns: the example of a useless test.
        /// </summary>
        [Test]
        public void Add_ChecksNothing()
        {
            SampleMath.Add(2, 3);
        }

        /// <summary>
        /// IsAdult classifies ages far from the boundary; the boundary 18 is left untested on purpose. The E2E tests set the
        /// variable to have a test that takes long without mutants.
        /// </summary>
        [Test]
        public void IsAdult_ClassifiesClearCases()
        {
            if (Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_SLOW") == "1")
            {
                Thread.Sleep(1500);
            }

            Assert.That(SampleMath.IsAdult(30), Is.True);
            Assert.That(SampleMath.IsAdult(5), Is.False);
        }

        /// <summary>
        /// Max returns the larger operand whichever side it is on.
        /// </summary>
        [Test]
        public void Max_ReturnsLarger()
        {
            Assert.That(SampleMath.Max(3, 1), Is.EqualTo(3));
            Assert.That(SampleMath.Max(1, 3), Is.EqualTo(3));
        }

        /// <summary>
        /// BothPositive is true only when both operands are above zero.
        /// </summary>
        [Test]
        public void BothPositive_RequiresBoth()
        {
            Assert.That(SampleMath.BothPositive(1, 1), Is.True);
            Assert.That(SampleMath.BothPositive(1, -1), Is.False);
            Assert.That(SampleMath.BothPositive(-1, 1), Is.False);
            Assert.That(SampleMath.BothPositive(0, 1), Is.False);
            Assert.That(SampleMath.BothPositive(1, 0), Is.False);
        }

        /// <summary>
        /// IsEnabled returns its flag.
        /// </summary>
        [Test]
        public void IsEnabled_FollowsFlag()
        {
            Assert.That(SampleMath.IsEnabled(true), Is.True);
            Assert.That(SampleMath.IsEnabled(false), Is.False);
        }

        /// <summary>
        /// Money.Sum adds the cents of both values.
        /// </summary>
        [Test]
        public void MoneySum_AddsCents()
        {
            Assert.That(Money.Sum(new Money(2), new Money(3)).Cents, Is.EqualTo(5));
        }

        /// <summary>
        /// Classify names sixteen.
        /// </summary>
        [Test]
        public void Classify_Sixteen()
        {
            Assert.That(SampleMath.Classify(16), Is.EqualTo("sixteen"));
        }

        /// <summary>
        /// ConstLimit is fifteen. No mutant changes a const, so this test detects none: the example of a test that
        /// can be removed.
        /// </summary>
        [Test]
        public void ConstLimit_IsFifteen()
        {
            Assert.That(SampleMath.ConstLimit, Is.EqualTo(15));
        }
    }
}
