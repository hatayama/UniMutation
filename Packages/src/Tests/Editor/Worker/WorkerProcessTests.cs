using System;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Worker;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniMutation.Editor.Tests.Worker
{
    [UnityPlatform(exclude = new[] { RuntimePlatform.WindowsEditor })]
    public class WorkerProcessTests
    {
        /// <summary>
        /// The exit code, standard output and standard error of the process come back separately.
        /// </summary>
        [Test]
        public void Run_ReturnsExitCodeAndBothOutputs()
        {
            WorkerProcessResult result = WorkerProcess.Run("/bin/sh", new[] { "-c", "echo out; echo err >&2; exit 3" }, 10);

            Assert.That(result.ExitCode, Is.EqualTo(3));
            Assert.That(result.StandardOutput, Is.EqualTo("out\n"));
            Assert.That(result.StandardError, Is.EqualTo("err\n"));
        }

        /// <summary>
        /// Each argument reaches the process as one argument, spaces included.
        /// </summary>
        [Test]
        public void Run_KeepsArgumentsWhole()
        {
            WorkerProcessResult result = WorkerProcess.Run("/bin/sh", new[] { "-c", "echo $# ${#1}", "sh", "a b", "c" }, 10);

            Assert.That(result.StandardOutput, Is.EqualTo("2 3\n"));
        }

        /// <summary>
        /// An argument with a double quote cannot be passed whole, so it is rejected before anything runs.
        /// </summary>
        [Test]
        public void Run_ArgumentWithQuote_Throws()
        {
            Assert.Throws<ArgumentException>(() => WorkerProcess.Run("/bin/sh", new[] { "-c", "echo \"hi\"" }, 10));
        }

        /// <summary>
        /// A process that writes a lot to both outputs finishes instead of blocking on a full pipe.
        /// </summary>
        [Test]
        public void Run_LotsOfOutputOnBothStreams_DoesNotBlock()
        {
            const string script =
                "i=0; while [ $i -lt 20000 ]; do echo 0123456789012345678901234567890123456789; " +
                "echo 0123456789012345678901234567890123456789 >&2; i=$((i+1)); done";

            WorkerProcessResult result = WorkerProcess.Run("/bin/sh", new[] { "-c", script }, 60);

            Assert.That(result.ExitCode, Is.EqualTo(0));
            Assert.That(result.StandardOutput.Length, Is.EqualTo(20000 * 41));
            Assert.That(result.StandardError.Length, Is.EqualTo(20000 * 41));
        }

        /// <summary>
        /// A process still running at the timeout is reported as timed out, and is no longer running afterwards.
        /// </summary>
        [Test]
        public void Run_PastTimeout_ThrowsAndStopsTheProcess()
        {
            string pidFile = Path.Combine(Path.GetTempPath(), "unimutation-pid-" + Guid.NewGuid().ToString("N"));
            Stopwatch stopwatch = Stopwatch.StartNew();

            Assert.Throws<WorkerTimeoutException>(
                () => WorkerProcess.Run("/bin/sh", new[] { "-c", "echo $$ > " + pidFile + "; exec sleep 30" }, 1));

            Assert.That(stopwatch.Elapsed.TotalSeconds, Is.LessThan(15));
            string pid = File.ReadAllText(pidFile).Trim();
            File.Delete(pidFile);
            // kill -0 only checks that the process exists; it fails once the process is gone.
            Assert.That(WorkerProcess.Run("/bin/sh", new[] { "-c", "kill -0 " + pid }, 10).ExitCode, Is.Not.EqualTo(0));
        }
    }
}
