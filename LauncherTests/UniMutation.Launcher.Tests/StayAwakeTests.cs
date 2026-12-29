using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace UniMutation.Launcher.Tests
{
    /// <summary>
    /// Asks the system itself whether something keeps the computer awake. Other tests run the launcher, which does that too.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class StayAwakeTests
    {
        private const uint SystemRequired = 1;

        /// <summary>
        /// The computer does not go to sleep by itself until the end, and may do so again after it. On Linux nothing is done.
        /// </summary>
        [TestMethod]
        public void Begin_KeepsTheComputerAwakeUntilTheEnd()
        {
            using (StayAwake.Begin())
            {
                IsKeptAwake().ShouldBe(!OperatingSystem.IsLinux());
            }

            IsKeptAwake().ShouldBeFalse();
        }

        private static bool IsKeptAwake()
        {
            if (OperatingSystem.IsWindows())
            {
                // Without the flag for a state that stays, this changes nothing and returns the state of the thread.
                return (SetThreadExecutionState(SystemRequired) & SystemRequired) != 0;
            }

            return ProcessFamily.IdsOf(Environment.ProcessId).Any(id => NameOf(id) == "caffeinate");
        }

        private static string NameOf(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return process.ProcessName;
            }
            catch (ArgumentException)
            {
                // It has ended since it was listed.
                return "";
            }
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);
    }
}
