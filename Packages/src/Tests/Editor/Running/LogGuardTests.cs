using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;
using UnityEngine;

namespace UniMutation.Editor.Tests.Running
{
    public class LogGuardTests
    {
        private const int Limit = 3;

        private LogGuard guard;

        [SetUp]
        public void SetUp()
        {
            FakeSwitch.DeadlineTimestamp = 99;
            FakeSwitch.GuardFired = false;
            SwitchData data = new SwitchData { assemblyName = typeof(FakeSwitch).Assembly.GetName().Name, typeName = typeof(FakeSwitch).FullName };
            guard = LogGuard.Install(Limit, SwitchAccess.Resolve(new[] { data }));
        }

        [TearDown]
        public void TearDown()
        {
            guard.Uninstall();
        }

        /// <summary>
        /// The limit is for each test. Together, the tests of a big project write more than any single test should, and a limit
        /// for all of them would have to be so high that one test could log for minutes before it is stopped.
        /// </summary>
        [Test]
        public void Tripped_TestsTogetherOverTheLimit_IsFalse()
        {
            for (int test = 0; test < 4; test++)
            {
                guard.ResetForTest();
                Write(Limit);
            }

            Assert.That(guard.Tripped, Is.False);
            Assert.That(FakeSwitch.DeadlineTimestamp, Is.EqualTo(99));
        }

        /// <summary>
        /// One test over the limit trips the guard and puts the deadline of the mutated code in the past. The run is about to be
        /// stopped, so the next test does not take that back.
        /// </summary>
        [Test]
        public void Tripped_OneTestOverTheLimit_StaysTrue()
        {
            guard.ResetForTest();
            Write(Limit + 1);
            bool tripped = guard.Tripped;
            guard.ResetForTest();

            Assert.That(tripped, Is.True);
            Assert.That(guard.Tripped, Is.True);
            Assert.That(FakeSwitch.DeadlineTimestamp, Is.EqualTo(0));
        }

        /// <summary>
        /// A test that does not end can fill the log only because it takes too long: what still runs around it, such as a handler of the
        /// update, throws the guard's exception each time. The log guard stops it too, but tells that the other guard was first.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void FollowsTimeout_TellsWhetherTheOtherGuardWasFirst(bool firedBefore)
        {
            guard.ResetForTest();
            FakeSwitch.GuardFired = firedBefore;
            Write(Limit + 1);
            // The deadline in the past makes the other guard fire as well.
            FakeSwitch.GuardFired = true;

            Assert.That(guard.Tripped, Is.True);
            Assert.That(guard.FollowsTimeout, Is.EqualTo(firedBefore));
        }

        /// <summary>
        /// What was first is told of the current run only.
        /// </summary>
        [Test]
        public void ResetForRun_AfterATimeout_ForgetsIt()
        {
            FakeSwitch.GuardFired = true;
            Write(Limit + 1);

            guard.ResetForRun();

            Assert.That((guard.Tripped, guard.FollowsTimeout), Is.EqualTo((false, false)));
        }

        private static void Write(int messages)
        {
            for (int index = 0; index < messages; index++)
            {
                Debug.Log("log guard test");
            }
        }

        // A stand-in for the switch that the worker generates.
        private static class FakeSwitch
        {
            public static int ActiveId;
            public static bool GuardsEnabled;
            public static long DeadlineTimestamp;
            public static bool GuardFired;
            public static string GuardFiredKind;
            public static bool[] Reached;
        }
    }
}
