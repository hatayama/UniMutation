using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Window;

namespace UniMutation.Editor.Tests.Window
{
    public class LastRunStoreTests
    {
        private string projectRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(Path.GetTempPath(), "unimutation-last-run-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(projectRoot, "Library", "UniMutation"));
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(projectRoot, true);
        }

        /// <summary>
        /// Before any run has ended there is no last run.
        /// </summary>
        [Test]
        public void LoadOrNull_NoFile_IsNull()
        {
            Assert.That(LastRunStore.LoadOrNull(projectRoot), Is.Null);
        }

        /// <summary>
        /// The file the launcher writes after a run is read field by field.
        /// </summary>
        [Test]
        public void LoadOrNull_ReadsTheLaunchersFile()
        {
            File.WriteAllText(LastRunPath(), "{\"exitCode\":4,\"outputDirectory\":\"<OUT>\",\"finishedAtUtc\":\"2026-01-01T00:00:00Z\",\"message\":\"\"}");

            LastRunData lastRun = LastRunStore.LoadOrNull(projectRoot);

            Assert.That(lastRun.exitCode, Is.EqualTo(4));
            Assert.That(lastRun.outputDirectory, Is.EqualTo("<OUT>"));
            Assert.That(lastRun.finishedAtUtc, Is.EqualTo("2026-01-01T00:00:00Z"));
        }

        /// <summary>
        /// The file the launcher writes when a run ended before it started is read with its reason.
        /// </summary>
        [Test]
        public void LoadOrNull_RunThatEndedBeforeItStarted_HasTheReason()
        {
            File.WriteAllText(LastRunPath(), "{\"exitCode\":64,\"outputDirectory\":\"\",\"finishedAtUtc\":\"2026-01-01T00:00:00Z\",\"message\":\"<REASON>\"}");

            LastRunData lastRun = LastRunStore.LoadOrNull(projectRoot);

            Assert.That(lastRun.exitCode, Is.EqualTo(64));
            Assert.That(lastRun.message, Is.EqualTo("<REASON>"));
        }

        /// <summary>
        /// A file that cannot be read, as one cut short, counts as no last run instead of stopping the window.
        /// </summary>
        [TestCase("{\"exitCode\":")]
        [TestCase("")]
        public void LoadOrNull_BrokenFile_IsNull(string text)
        {
            File.WriteAllText(LastRunPath(), text);

            Assert.That(LastRunStore.LoadOrNull(projectRoot), Is.Null);
        }

        private string LastRunPath()
        {
            return Path.Combine(projectRoot, "Library", "UniMutation", "last-run.json");
        }
    }
}
