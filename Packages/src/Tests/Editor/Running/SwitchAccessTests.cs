using System;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class SwitchAccessTests
    {
        [SetUp]
        public void SetUp()
        {
            SwitchAccess access = Resolve(typeof(FirstSwitch), typeof(SecondSwitch));
            access.SetActiveId(-1);
            access.ResetGuard();
            access.ExchangeReached(null);
        }

        /// <summary>
        /// Every switch gets the same mutant, deadline and guard setting, because only the one whose target has the mutant
        /// acts on them.
        /// </summary>
        [Test]
        public void Set_ReachesEverySwitch()
        {
            SwitchAccess access = Resolve(typeof(FirstSwitch), typeof(SecondSwitch));

            access.SetActiveId(7);
            access.SetGuardsEnabled(true);
            access.SetDeadline(99);

            Assert.That(new[] { FirstSwitch.ActiveId, SecondSwitch.ActiveId }, Is.EqualTo(new[] { 7, 7 }));
            Assert.That(new[] { FirstSwitch.GuardsEnabled, SecondSwitch.GuardsEnabled }, Is.EqualTo(new[] { true, true }));
            Assert.That(new[] { FirstSwitch.DeadlineTimestamp, SecondSwitch.DeadlineTimestamp }, Is.EqualTo(new[] { 99L, 99L }));
        }

        /// <summary>
        /// A guard that fired in any of the targets is seen, with its kind, until it is reset.
        /// </summary>
        [Test]
        public void GuardFired_InTheSecondSwitch_IsSeenUntilReset()
        {
            SwitchAccess access = Resolve(typeof(FirstSwitch), typeof(SecondSwitch));
            Assert.That(access.GuardFired, Is.False);
            Assert.That(access.GuardFiredKind, Is.Null);

            SecondSwitch.GuardFired = true;
            SecondSwitch.GuardFiredKind = "Loop";

            Assert.That(access.GuardFired, Is.True);
            Assert.That(access.GuardFiredKind, Is.EqualTo("Loop"));

            access.ResetGuard();

            Assert.That(access.GuardFired, Is.False);
            Assert.That(access.GuardFiredKind, Is.Null);
        }

        /// <summary>
        /// A guard of the runner is seen like one in the mutated code. The kind of the one that came first stays.
        /// </summary>
        [Test]
        public void RecordGuard_KeepsTheFirstKind()
        {
            SwitchAccess access = Resolve(typeof(FirstSwitch), typeof(SecondSwitch));
            access.RecordGuard("Wait");
            bool fired = access.GuardFired;
            string kind = access.GuardFiredKind;
            access.ResetGuard();
            SecondSwitch.GuardFired = true;
            SecondSwitch.GuardFiredKind = "Loop";

            access.RecordGuard("Wait");

            Assert.That(fired, Is.True);
            Assert.That(kind, Is.EqualTo("Wait"));
            Assert.That(access.GuardFiredKind, Is.EqualTo("Loop"));
        }

        /// <summary>
        /// The marks of all the targets are in one array, since no two of them have a mutant with the same id.
        /// </summary>
        [Test]
        public void ExchangeReached_ReturnsTheMarksOfEverySwitch()
        {
            SwitchAccess access = Resolve(typeof(FirstSwitch), typeof(SecondSwitch));
            Assert.That(access.ExchangeReached(new bool[3]), Is.Null);

            FirstSwitch.Reached[0] = true;
            SecondSwitch.Reached[2] = true;

            Assert.That(access.ExchangeReached(null), Is.EqualTo(new[] { true, false, true }));
            Assert.That(FirstSwitch.Reached, Is.Null);
            Assert.That(SecondSwitch.Reached, Is.Null);
        }

        /// <summary>
        /// A switch that is not in its assembly is an error even when another one is there: the mutants of its target would
        /// all look like survivors. So is a session without any switch.
        /// </summary>
        [Test]
        public void Resolve_MissingSwitch_Throws()
        {
            SwitchData missing = Data(typeof(SecondSwitch));
            missing.typeName = "UniMutation.Generated.NoSwitch";

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => SwitchAccess.Resolve(new[] { Data(typeof(FirstSwitch)), missing }));

            Assert.That(error.Message, Does.Contain("UniMutation.Generated.NoSwitch"));
            Assert.Throws<InvalidOperationException>(() => SwitchAccess.Resolve(new SwitchData[0]));
        }

        private static SwitchAccess Resolve(Type first, Type second)
        {
            return SwitchAccess.Resolve(new[] { Data(first), Data(second) });
        }

        private static SwitchData Data(Type type)
        {
            return new SwitchData { assemblyName = type.Assembly.GetName().Name, typeName = type.FullName };
        }

        // Stand-ins for the switches that the worker generates.
        private static class FirstSwitch
        {
            public static int ActiveId;
            public static bool GuardsEnabled;
            public static long DeadlineTimestamp;
            public static bool GuardFired;
            public static string GuardFiredKind;
            public static bool[] Reached;
        }

        private static class SecondSwitch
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
