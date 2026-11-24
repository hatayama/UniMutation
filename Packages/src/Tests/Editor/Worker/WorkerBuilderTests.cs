using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Worker;

namespace UniMutation.Editor.Tests.Worker
{
    public class WorkerBuilderTests
    {
        private string sources = "";

        [SetUp]
        public void SetUp()
        {
            sources = Path.Combine(Path.GetTempPath(), "unimutation-worker-src-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(sources, "Reporting", "Viewer"));
            File.WriteAllText(Path.Combine(sources, "Program.cs"), "class Program { }");
            File.WriteAllText(Path.Combine(sources, "Reporting", "Viewer", WorkerBuilder.ViewerFileName), "viewer");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(sources, true);
        }

        /// <summary>
        /// The same sources, Unity version and compiler give the same cache key, so a built worker is reused.
        /// </summary>
        [Test]
        public void CacheKey_SameInputs_IsStable()
        {
            Assert.That(Key(), Is.EqualTo(Key()));
            Assert.That(Key(), Has.Length.EqualTo(16));
        }

        /// <summary>
        /// Changing a source, the report viewer, the Unity version or the compiler gives a new key, so the worker is
        /// built again instead of an outdated one being reused.
        /// </summary>
        [Test]
        public void CacheKey_AnyInputChanged_Changes()
        {
            string original = Key();

            File.WriteAllText(Path.Combine(sources, "Program.cs"), "class Program { int x; }");
            string sourceChanged = Key();
            File.WriteAllText(Path.Combine(sources, "Reporting", "Viewer", WorkerBuilder.ViewerFileName), "viewer 2");
            string viewerChanged = Key();

            Assert.That(sourceChanged, Is.Not.EqualTo(original));
            Assert.That(viewerChanged, Is.Not.EqualTo(sourceChanged));
            Assert.That(WorkerBuilder.CacheKey(sources, "6000.3.29f1", "/csc"), Is.Not.EqualTo(viewerChanged));
            Assert.That(WorkerBuilder.CacheKey(sources, "6000.0.85f2", "/other-csc"), Is.Not.EqualTo(viewerChanged));
        }

        /// <summary>
        /// A source folder without the report viewer cannot build a worker that writes HTML reports.
        /// </summary>
        [Test]
        public void CacheKey_NoViewer_Throws()
        {
            File.Delete(Path.Combine(sources, "Reporting", "Viewer", WorkerBuilder.ViewerFileName));

            Assert.Throws<WorkerBuildException>(() => Key());
        }

        private string Key()
        {
            return WorkerBuilder.CacheKey(sources, "6000.0.85f2", "/csc");
        }
    }
}
