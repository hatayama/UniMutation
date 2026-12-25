using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using UnityEditor;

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
        /// Add returns the sum of its operands. The cases have the same name, because it tells only the type of their argument, and
        /// the first one passes with a difference too.
        /// </summary>
        [TestCaseSource(nameof(Sums))]
        public void Add_ReturnsSumOfSource(Sum sum)
        {
            Assert.That(SampleMath.Add(sum.Left, sum.Right), Is.EqualTo(sum.Total));
        }

        private static IEnumerable<Sum> Sums()
        {
            yield return new Sum { Left = 2, Right = 0, Total = 2 };
            yield return new Sum { Left = 2, Right = 3, Total = 5 };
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
        /// Add returns the sum of its operands. The case with zeros passes with a subtraction too: the example of a case that adds nothing
        /// to a useful test.
        /// </summary>
        [TestCase(0, 0, 0)]
        [TestCase(7, 1, 8)]
        public void Add_ReturnsSumOf(int a, int b, int sum)
        {
            Assert.That(SampleMath.Add(a, b), Is.EqualTo(sum));
        }

        /// <summary>
        /// Runs Add and checks only an asset, as a test of a prefab runs the code of its components. No mutant changes an asset, so this
        /// test detects none, but it is not useless.
        /// </summary>
        [Test]
        public void Add_ChecksAnAsset()
        {
            SampleMath.Add(2, 3);

            Assert.That(AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/UniMutationSample/Tests/SampleMathTests.cs"), Is.Not.Null);
        }

        /// <summary>
        /// IsAdult classifies ages far from the boundary; the boundary 18 is left untested on purpose. The E2E tests set the
        /// variable to the milliseconds that this test takes on top, to have one that takes long without mutants.
        /// </summary>
        [Test]
        public void IsAdult_ClassifiesClearCases()
        {
            if (int.TryParse(Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_SLOW"), out int milliseconds))
            {
                Thread.Sleep(milliseconds);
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

        /// <summary>
        /// The operands of a sum and what it has to be.
        /// </summary>
        public sealed class Sum
        {
            public int Left { get; set; }

            public int Right { get; set; }

            public int Total { get; set; }
        }
    }
}
