using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.Launcher.Tests.Watchdog
{
    /// <summary>
    /// The watchdog cases against the launcher's C# watchdog.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class LauncherWatchdogCaseTests : WatchdogCaseTestsBase
    {
        // .NET reports a process killed by SIGKILL as 128 + 9 on Unix; a process killed on Windows ends with -1.
        protected override int KilledCode => OperatingSystem.IsWindows() ? -1 : 137;

        internal override IWatchdogUnderTest CreateWatchdog()
        {
            return new LauncherWatchdog();
        }

        /// <summary>
        /// Runs the C# watchdog in the test process; the processes it starts inherit the environment set here.
        /// </summary>
        private sealed class LauncherWatchdog : IWatchdogUnderTest
        {
            public int Run(
                string unity,
                string project,
                string output,
                int staleSeconds,
                int graceSeconds,
                int memoryLimitMb,
                bool stopAfterPrepare,
                IReadOnlyList<string> unityArguments,
                IReadOnlyDictionary<string, string> environment)
            {
                Dictionary<string, string?> previous = new Dictionary<string, string?>();
                foreach (KeyValuePair<string, string> variable in environment)
                {
                    previous[variable.Key] = Environment.GetEnvironmentVariable(variable.Key);
                    Environment.SetEnvironmentVariable(variable.Key, variable.Value);
                }

                try
                {
                    WatchdogSettings settings = new WatchdogSettings(
                        unity, project, output, staleSeconds, graceSeconds, memoryLimitMb, stopAfterPrepare, unityArguments);
                    return new global::UniMutation.Launcher.Watchdog(
                        settings, TextWriter.Null, new StopRequest(), () => DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Run();
                }
                finally
                {
                    foreach (KeyValuePair<string, string?> variable in previous)
                    {
                        Environment.SetEnvironmentVariable(variable.Key, variable.Value);
                    }
                }
            }
        }
    }
}
