using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    [TestClass]
    public sealed class ExtendedSampleRunTests
    {
        // All 18 types, so the Math and StringMethod methods, which the default list leaves out, are mutated too.
        private const string AllMutators =
            "Arithmetic,Equality,Logical,Boolean,Bitwise,Assignment,Unary,Update,String,NullCoalescing,Conditional,Checked,"
            + "Linq,Initializer,Statement,Block,Math,StringMethod";

        /// <summary>
        /// A whole run on the extended sample with every mutator type puts the sample back, writes every report, and
        /// gives each mutant the outcome in expected-outcomes-extended.tsv.
        /// </summary>
        [TestMethod]
        public void Run_AllMutators_MatchesTheExpectedOutcomes()
        {
            WholeRun run = WholeRun.Run(
                "e2e-run-extended", "UniMutation.Sample.ExtendedTarget", "UniMutation.Sample.ExtendedTests", AllMutators,
                "expected-outcomes-extended.tsv");

            run.FailIfAny();
        }
    }
}
