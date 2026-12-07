using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace UniMutationSample.Tests
{
    public class SampleReachTests
    {
        private int prepared;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            prepared = SampleReach.Prepare(3);
        }

        /// <summary>
        /// The one-time setup prepared the double. The test itself does not run the code that did.
        /// </summary>
        [Test]
        public void Prepare_IsDoubled()
        {
            Assert.That(prepared, Is.EqualTo(6));
        }

        /// <summary>
        /// Triple returns three times its operand, whatever the test case is called.
        /// </summary>
        [TestCase("a;b, (c) \"d\"")]
        [TestCase("!^.*$\\")]
        [TestCase("line\nbreak\tand tab")]
        [TestCase("日本語")]
        public void Triple_ReturnsTriple(string name)
        {
            Assert.That(SampleReach.Triple(name.Length), Is.EqualTo(name.Length + name.Length + name.Length));
        }

        /// <summary>
        /// Quadruple returns four times its operand. The test has another name in every run.
        /// </summary>
        [TestCaseSource(nameof(RenamedCases))]
        public void Quadruple_ReturnsQuadruple(int a)
        {
            Assert.That(SampleReach.Quadruple(a), Is.EqualTo(a + a + a + a));
        }

        private static IEnumerable<TestCaseData> RenamedCases()
        {
            yield return new TestCaseData(SampleReach.Operand(1)).SetName("Quadruple_" + Guid.NewGuid().ToString("N"));
        }
    }
}
