using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Tests.Preparation
{
    public class CompilerArgumentDefinesTests
    {
        /// <summary>
        /// Each way the compiler takes a define option adds its symbols: -define:, -d:, with / and in any case.
        /// </summary>
        [TestCase("-define:A")]
        [TestCase("-d:A")]
        [TestCase("/define:A")]
        [TestCase("/d:A")]
        [TestCase("-DEFINE:A")]
        [TestCase("  -define:A  ")]
        public void Parse_DefineOption_AddsItsSymbol(string argument)
        {
            Assert.That(CompilerArgumentDefines.Parse(new[] { argument }), Is.EqualTo(new[] { "A" }));
        }

        /// <summary>
        /// A value with several symbols adds each of them, in order, without the empty ones and the spaces around them.
        /// </summary>
        [Test]
        public void Parse_SeveralSymbols_AddsEach()
        {
            IReadOnlyList<string> defines = CompilerArgumentDefines.Parse(new[] { "-define:A;B, C;;", "-d:D" });

            Assert.That(defines, Is.EqualTo(new[] { "A", "B", "C", "D" }));
        }

        /// <summary>
        /// Other options, and options whose name only starts like a define option, add nothing.
        /// </summary>
        [TestCase("-nullable:enable")]
        [TestCase("-deterministic")]
        [TestCase("-debug:portable")]
        [TestCase("-defineX:A")]
        [TestCase("define:A")]
        [TestCase("-:A")]
        public void Parse_OtherOption_AddsNothing(string argument)
        {
            Assert.That(CompilerArgumentDefines.Parse(new[] { argument }), Is.Empty);
        }
    }
}
