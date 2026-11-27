using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.Launcher.Tests.Watchdog
{
    /// <summary>
    /// The watchdog cases against watchdog.sh, which the C# watchdog replaces.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class ShellWatchdogCaseTests : WatchdogCaseTestsBase
    {
        protected override int KilledCode => 137;

        internal override IWatchdogUnderTest CreateWatchdog()
        {
            if (OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("watchdog.sh needs a POSIX shell");
            }

            return new ShellWatchdog();
        }
    }
}
