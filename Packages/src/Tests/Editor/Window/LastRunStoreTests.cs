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
        /// The file in the form the launcher writes is read field by field, with the reason of a run that ended before
        /// it started.
        /// </summary>
        [Test]
        public void LoadOrNull_ReadsTheLaunchersFile()
        {
            File.WriteAllText(LastRunPath(), "{\"exitCode\":64,\"outputDirectory\":\"\",\"finishedAtUtc\":\"2026-01-01T00:00:00Z\",\"message\":\"<REASON>\"}");

            LastRunData lastRun = LastRunStore.LoadOrNull(projectRoot);

            Assert.That(lastRun.exitCode, Is.EqualTo(64));
            Assert.That(lastRun.outputDirectory, Is.EqualTo(""));
            Assert.That(lastRun.finishedAtUtc, Is.EqualTo("2026-01-01T00:00:00Z"));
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
