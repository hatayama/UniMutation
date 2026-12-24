using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class MutantChancesTests
    {
        private const double FirstGuess = 0.1;
        private const double OwnWeight = 0.5;

        /// <summary>
        /// Before any mutant has run, every mutant has the first guess.
        /// </summary>
        [Test]
        public void Of_NothingHasRun_IsTheFirstGuess()
        {
            MutantChances chances = Chances(Mutant("WholeBody", "Block", "A.cs"));

            Assert.That(chances.Of(0), Is.EqualTo(FirstGuess).Within(1e-9));
        }

        /// <summary>
        /// What happens with a mutant counts for the mutants of the same kind of code, also in another file and by another mutator, and
        /// not for those of another kind.
        /// </summary>
        [Test]
        public void Of_SameKind_LearnsFromTheOthers()
        {
            MutantChances chances = Chances(
                Mutant("Precondition", "Equality", "A.cs"), Mutant("Precondition", "Boolean", "B.cs"), Mutant("WholeBody", "Block", "A.cs"));

            chances.Add(0, 1, 0);

            Assert.That(chances.Of(1), Is.LessThan(FirstGuess));
            Assert.That(chances.Of(2), Is.EqualTo(FirstGuess).Within(1e-9));
        }

        /// <summary>
        /// The closer a mutant is to the one that ran, the more it learns: first the kind, then the mutator, then how many tests
        /// reach it.
        /// </summary>
        [Test]
        public void Of_CloserMutant_LearnsMore()
        {
            MutantRecordData[] mutants =
            {
                Mutant("Other", "Block", "A.cs"), Mutant("Other", "Equality", "B.cs"), Mutant("Other", "Block", "C.cs"), Mutant("Other", "Block", "D.cs"),
            };
            int[] reachingTests = { 1, 1, 200, 1 };
            MutantChances chances = new MutantChances(Numbered(mutants), reachingTests, FirstGuess, OwnWeight);

            chances.Add(0, 1, 1);

            double[] others = { chances.Of(1), chances.Of(2), chances.Of(3) };
            Assert.That(others, Is.Ordered);
            Assert.That(others, Is.Unique);
            Assert.That(chances.Of(0), Is.GreaterThan(others[2]), "the file counts too");
        }

        /// <summary>
        /// A mutant counts once for those like it, however many tests ran with it and in however many parts. Otherwise one mutant in
        /// a common setup would decide about all the others.
        /// </summary>
        [Test]
        public void Of_MutantRanWithManyTests_CountsOnceForTheOthers()
        {
            MutantRecordData[] mutants = { Mutant("Other", "Block", "A.cs"), Mutant("Other", "Block", "A.cs") };
            MutantChances once = Chances(mutants);
            MutantChances often = Chances(mutants);

            once.Add(0, 1, 1);
            often.Add(0, 100, 100);
            often.Add(0, 100, 100);

            Assert.That(often.Of(1), Is.EqualTo(once.Of(1)).Within(1e-9));
        }

        /// <summary>
        /// What a mutant did to the first tests tells most about what it will do to the next: most mutants fail nearly all the tests
        /// that reach them, or none.
        /// </summary>
        [Test]
        public void Of_MutantThatRanItself_FollowsItsOwnTests()
        {
            MutantChances chances = Chances(Enumerable.Range(0, 3).Select(_ => Mutant("Other", "Block", "A.cs")).ToArray());

            chances.Add(0, 1, 1);
            chances.Add(1, 10, 0);

            Assert.That(chances.Of(0), Is.GreaterThan(0.6));
            Assert.That(chances.Of(1), Is.LessThan(0.02));
            Assert.That(chances.Of(2), Is.InRange(0.05, 0.6));
        }

        private static MutantChances Chances(params MutantRecordData[] mutants)
        {
            return new MutantChances(Numbered(mutants), mutants.Select(_ => 1).ToArray(), FirstGuess, OwnWeight);
        }

        private static MutantRecordData[] Numbered(MutantRecordData[] mutants)
        {
            for (int id = 0; id < mutants.Length; id++)
            {
                mutants[id].id = id;
            }

            return mutants;
        }

        private static MutantRecordData Mutant(string kind, string mutator, string file)
        {
            return new MutantRecordData { kind = kind, mutatorName = mutator, relativePath = file };
        }
    }
}
