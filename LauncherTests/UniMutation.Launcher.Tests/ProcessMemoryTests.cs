using System;
using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace UniMutation.Launcher.Tests
{
    [TestClass]
    public class ProcessMemoryTests
    {
        /// <summary>
        /// On Linux, what was swapped out counts too. Without it, an Editor that fills the machine's memory seems to get smaller.
        /// </summary>
        [TestMethod]
        public void BytesInStatus_AddsTheSwappedOutMemory()
        {
            const string status = "Name:\tUnity\nVmPeak:\t 9000000 kB\nVmRSS:\t    2048 kB\nRssAnon:\t    1024 kB\nVmSwap:\t    4096 kB\nThreads:\t9\n";

            ProcessMemory.BytesInStatus(status).ShouldBe(6144L * 1024);
        }

        /// <summary>
        /// A process that is ending has no memory lines any more.
        /// </summary>
        [TestMethod]
        public void BytesInStatus_WithoutMemoryLines_IsZero()
        {
            ProcessMemory.BytesInStatus("Name:\tUnity\nState:\tZ (zombie)\n").ShouldBe(0);
        }

        /// <summary>
        /// The number follows what the process allocates, on every system.
        /// </summary>
        [TestMethod]
        public void FamilyMb_GrowsWithTheAllocatedMemory()
        {
            const int megabytes = 256;
            using Process self = Process.GetCurrentProcess();
            long before = ProcessMemory.FamilyMb(self);

            byte[] held = new byte[megabytes * 1024 * 1024];
            new Random(1).NextBytes(held);
            long after = ProcessMemory.FamilyMb(self);
            GC.KeepAlive(held);

            before.ShouldBeGreaterThan(0);
            (after - before).ShouldBeInRange(megabytes / 2, megabytes * 2);
        }

        /// <summary>
        /// A process that has ended uses nothing, so the watchdog goes on to see that it ended.
        /// </summary>
        [TestMethod]
        public void FamilyMb_EndedProcess_IsZero()
        {
            using Process process = Process.Start(new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true })!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            ProcessMemory.FamilyMb(process).ShouldBe(0);
        }
    }
}
