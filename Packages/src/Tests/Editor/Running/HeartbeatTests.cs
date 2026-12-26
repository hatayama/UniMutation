using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class HeartbeatTests
    {
        private string path;
        private double seconds;

        [SetUp]
        public void SetUp()
        {
            path = Path.Combine(Path.GetTempPath(), "UniMutationHeartbeat-" + Guid.NewGuid().ToString("N"));
            seconds = 100;
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(path);
        }

        /// <summary>
        /// A step that takes longer than the last one tells so before it starts, because nothing can be written while it keeps the main
        /// thread busy. The seconds are whole ones and never too few.
        /// </summary>
        [Test]
        public void StepStarts_LongerThanTheLastOne_IsWrittenAtOnce()
        {
            Heartbeat heartbeat = new Heartbeat(path, () => seconds);

            heartbeat.StepStarts(0);
            Assert.That(File.ReadAllText(path), Is.EqualTo("0"));
            heartbeat.StepStarts(74.2);
            Assert.That(File.ReadAllText(path), Is.EqualTo("75"));
        }

        /// <summary>
        /// Fast tests follow each other by the thousand, and writing a file for each of them would take longer than they do.
        /// </summary>
        [Test]
        public void StepStarts_NotLongerThanTheLastOne_IsWrittenOnceASecond()
        {
            Heartbeat heartbeat = new Heartbeat(path, () => seconds);
            heartbeat.StepStarts(75);
            File.Delete(path);

            heartbeat.StepStarts(75);
            heartbeat.StepStarts(1);
            seconds += 0.9;
            heartbeat.StepStarts(1);
            Assert.That(File.Exists(path), Is.False);

            seconds += 0.1;
            heartbeat.StepStarts(1);
            Assert.That(File.ReadAllText(path), Is.EqualTo("1"));
        }

        /// <summary>
        /// The first mutant can freeze the Editor right after the tests have run without mutants. The watchdog would then wait ten minutes
        /// for nothing. While they run, the file is not written for each of them.
        /// </summary>
        [Test]
        public void StepStarts_AfterUnmeasuredWork_IsWrittenAtOnce()
        {
            Heartbeat heartbeat = new Heartbeat(path, () => seconds);
            heartbeat.StepStarts(Heartbeat.Unmeasured);
            File.Delete(path);

            heartbeat.StepStarts(Heartbeat.Unmeasured);
            Assert.That(File.Exists(path), Is.False);

            heartbeat.StepStarts(1);
            Assert.That(File.ReadAllText(path), Is.EqualTo("1"));
        }

        /// <summary>
        /// Before the first step no mutant is on that could freeze the Editor, which can still be busy with its own start.
        /// </summary>
        [Test]
        public void WriteThrottled_BeforeTheFirstStep_AsksForTheTimeOfUnmeasuredWork()
        {
            Heartbeat heartbeat = new Heartbeat(path, () => seconds);

            heartbeat.WriteThrottled();

            Assert.That(File.ReadAllText(path), Is.EqualTo("600"));
        }

        /// <summary>
        /// Every update of the Editor shows that it works, also in the middle of a test that takes many of them.
        /// </summary>
        [Test]
        public void WriteThrottled_OnceASecond_KeepsTheSecondsOfTheStep()
        {
            Heartbeat heartbeat = new Heartbeat(path, () => seconds);
            heartbeat.StepStarts(30);
            File.Delete(path);

            seconds += 0.5;
            heartbeat.WriteThrottled();
            Assert.That(File.Exists(path), Is.False);

            seconds += 0.5;
            heartbeat.WriteThrottled();
            Assert.That(File.ReadAllText(path), Is.EqualTo("30"));
        }
    }
}
