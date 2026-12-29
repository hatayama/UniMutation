using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace UniMutation.Launcher.Tests
{
    [TestClass]
    public sealed class WakeTimeTests
    {
        /// <summary>
        /// Looks that come a few seconds late, as on a busy computer, are no sleep.
        /// </summary>
        [TestMethod]
        public void Look_ALittleLate_IsNoSleep()
        {
            WakeTime wake = new WakeTime(100);

            long[] slept = new long[] { 102, 104, 114, 116 }.Select(wake.Look).ToArray();

            slept.ShouldBe(new long[] { 0, 0, 0, 0 });
            wake.Latest.ShouldBe(100);
            wake.HasSlept.ShouldBeFalse();
        }

        /// <summary>
        /// A look that comes much later than the one before tells that the computer slept in between, and each such look counts.
        /// </summary>
        [TestMethod]
        public void Look_MuchLater_TellsWhenTheComputerWokeUp()
        {
            WakeTime wake = new WakeTime(100);

            wake.Look(102);
            wake.Look(702).ShouldBe(600);
            wake.Latest.ShouldBe(702);
            wake.Look(704).ShouldBe(0);
            wake.Latest.ShouldBe(702);
            wake.HasSlept.ShouldBeTrue();
            wake.Look(1704).ShouldBe(1000);
            wake.Latest.ShouldBe(1704);
        }

        /// <summary>
        /// The computer can fall asleep before the first look, while the Editor starts.
        /// </summary>
        [TestMethod]
        public void Look_FirstOneMuchLater_CountsFromTheStart()
        {
            WakeTime wake = new WakeTime(100);

            wake.Look(700).ShouldBe(600);

            wake.Latest.ShouldBe(700);
        }
    }
}
