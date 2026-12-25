using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace UniMutationSample.ExtendedTests
{
    public class SampleTextTests
    {
        /// <summary>
        /// Bitwise keeps only the bits set in both operands.
        /// </summary>
        [Test]
        public void Bitwise_KeepsCommonBits()
        {
            Assert.That(SampleText.Bitwise(6, 3), Is.EqualTo(2));
        }

        /// <summary>
        /// Assignment adds the step to the total.
        /// </summary>
        [Test]
        public void Assignment_AddsTheStep()
        {
            Assert.That(SampleText.Assignment(10, 3), Is.EqualTo(13));
        }

        /// <summary>
        /// Unary negates its operand.
        /// </summary>
        [Test]
        public void Unary_Negates()
        {
            Assert.That(SampleText.Unary(4), Is.EqualTo(-4));
        }

        /// <summary>
        /// Update counts one up.
        /// </summary>
        [Test]
        public void Update_CountsUp()
        {
            Assert.That(SampleText.Update(1), Is.EqualTo(2));
        }

        /// <summary>
        /// String greets the name. Only the start is checked, so the mutant that drops the closing "!" survives: the
        /// example of a string the tests do not look at.
        /// </summary>
        [Test]
        public void String_GreetsTheName()
        {
            Assert.That(SampleText.String("Ann"), Does.StartWith("Hello, Ann"));
        }

        /// <summary>
        /// NullCoalescing keeps a given name and falls back to "anonymous" for none.
        /// </summary>
        [Test]
        public void NullCoalescing_FallsBackForNull()
        {
            Assert.That(SampleText.NullCoalescing("Ann"), Is.EqualTo("Ann"));
            Assert.That(SampleText.NullCoalescing(null), Is.EqualTo("anonymous"));
        }

        /// <summary>
        /// Conditional picks 10 when high and 1 otherwise.
        /// </summary>
        [Test]
        public void Conditional_PicksByTheFlag()
        {
            Assert.That(SampleText.Conditional(true), Is.EqualTo(10));
            Assert.That(SampleText.Conditional(false), Is.EqualTo(1));
        }

        /// <summary>
        /// Checked adds, and throws when the sum overflows.
        /// </summary>
        [Test]
        public void Checked_ThrowsOnOverflow()
        {
            Assert.That(SampleText.Checked(2, 3), Is.EqualTo(5));
            Assert.Throws<OverflowException>(() => SampleText.Checked(int.MaxValue, 1));
        }

        /// <summary>
        /// Linq returns the smallest value. An empty array is never passed, so the mutant that turns First into
        /// FirstOrDefault survives: the example of an input the tests do not try.
        /// </summary>
        [Test]
        public void Linq_ReturnsTheSmallest()
        {
            Assert.That(SampleText.Linq(new[] { 3, 1, 2 }), Is.EqualTo(1));
        }

        /// <summary>
        /// Initializer counts the three values it starts with.
        /// </summary>
        [Test]
        public void Initializer_HasThreeValues()
        {
            Assert.That(SampleText.Initializer(), Is.EqualTo(3));
        }

        /// <summary>
        /// Statement returns a list that holds the value.
        /// </summary>
        [Test]
        public void Statement_AddsTheValue()
        {
            Assert.That(SampleText.Statement(5), Is.EqualTo(new List<int> { 5 }));
        }

        /// <summary>
        /// Block tells zero from other values.
        /// </summary>
        [Test]
        public void Block_TellsZeroApart()
        {
            Assert.That(SampleText.Block(0), Is.EqualTo("zero"));
            Assert.That(SampleText.Block(5), Is.EqualTo("other"));
        }

        /// <summary>
        /// Math rounds down.
        /// </summary>
        [Test]
        public void Math_RoundsDown()
        {
            Assert.That(SampleText.Math(2.5), Is.EqualTo(2.0));
        }

        /// <summary>
        /// StringMethod turns the text to upper case.
        /// </summary>
        [Test]
        public void StringMethod_UpperCases()
        {
            Assert.That(SampleText.StringMethod("Abc"), Is.EqualTo("ABC"));
        }

        /// <summary>
        /// Show writes the value. It runs a sum of the other target, which this test has no reason to check: the example of a test that is
        /// not useless, but notices no mutant of a target that it only passes through.
        /// </summary>
        [Test]
        public void Show_WritesTheValue()
        {
            Assert.That(SampleText.Show(4), Is.EqualTo("4"));
        }
    }
}
