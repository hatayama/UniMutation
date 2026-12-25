using NUnit.Framework;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Tests.Protocol
{
    public class TestRecordDataTests
    {
        /// <summary>
        /// Code that runs only once in an Editor runs in the first test that needs it, which can be another one in the next launch. The
        /// mutants that the test has met already are still among those it reaches.
        /// </summary>
        [Test]
        public void TakeReached_FewerThanTheTestHasMet_KeepsThoseItHasMet()
        {
            TestRecordData test = new TestRecordData();
            test.TakeReached(3);
            test.TakeTried();
            test.TakeTried();

            test.TakeReached(0);
            int afterNone = test.reached;
            test.TakeReached(4);

            Assert.That(afterNone, Is.EqualTo(2));
            Assert.That(test.reached, Is.EqualTo(4));
        }

        /// <summary>
        /// A test with another name in every launch never runs again, so it is not one that met mutants and noticed none of them.
        /// </summary>
        [Test]
        public void TakeReached_NoneBeforeTheTestHasMetAny_IsNone()
        {
            TestRecordData test = new TestRecordData();
            test.TakeReached(3);

            test.TakeReached(0);

            Assert.That(test.reached, Is.EqualTo(0));
        }

        /// <summary>
        /// The mutants of two launches can be others, so together a test can meet more than it reaches in either of them. A report that it
        /// passed with 3 of 2 mutants would make no sense.
        /// </summary>
        [Test]
        public void TakeTried_MoreThanTheTestReachesInOneLaunch_RaisesReached()
        {
            TestRecordData test = new TestRecordData();
            test.TakeReached(2);

            test.TakeTried();
            int whileFewer = test.reached;
            test.TakeTried();
            test.TakeTried();

            Assert.That(whileFewer, Is.EqualTo(2));
            Assert.That(test.tried, Is.EqualTo(3));
            Assert.That(test.reached, Is.EqualTo(3));
        }
    }
}
