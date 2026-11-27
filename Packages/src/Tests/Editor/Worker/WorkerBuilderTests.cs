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
            File.WriteAllText(Path.Combine(sources, "Reporting", "Viewer", WorkerBuilder.NoticesFileName), "notices");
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
        /// Changing a source, the report viewer, its third-party notices, the Unity version or the compiler gives a new
        /// key, so the worker is built again instead of an outdated one being reused.
        /// </summary>
        [Test]
        public void CacheKey_AnyInputChanged_Changes()
        {
            string original = Key();

            File.WriteAllText(Path.Combine(sources, "Program.cs"), "class Program { int x; }");
            string sourceChanged = Key();
            File.WriteAllText(Path.Combine(sources, "Reporting", "Viewer", WorkerBuilder.ViewerFileName), "viewer 2");
            string viewerChanged = Key();
            File.WriteAllText(Path.Combine(sources, "Reporting", "Viewer", WorkerBuilder.NoticesFileName), "notices 2");
            string noticesChanged = Key();

            Assert.That(sourceChanged, Is.Not.EqualTo(original));
            Assert.That(viewerChanged, Is.Not.EqualTo(sourceChanged));
            Assert.That(noticesChanged, Is.Not.EqualTo(viewerChanged));
            Assert.That(WorkerBuilder.CacheKey(sources, "6000.3.29f1", "/csc"), Is.Not.EqualTo(noticesChanged));
            Assert.That(WorkerBuilder.CacheKey(sources, "6000.0.85f2", "/other-csc"), Is.Not.EqualTo(noticesChanged));
        }

        /// <summary>
        /// A source folder without the report viewer or its third-party notices cannot build a worker that writes
        /// complete HTML reports.
        /// </summary>
        [TestCase(WorkerBuilder.ViewerFileName)]
        [TestCase(WorkerBuilder.NoticesFileName)]
        public void CacheKey_RequiredFileMissing_Throws(string fileName)
        {
            File.Delete(Path.Combine(sources, "Reporting", "Viewer", fileName));

            Assert.Throws<WorkerBuildException>(() => Key());
        }

        /// <summary>
        /// The worker is compiled only against managed assemblies: the Windows runtime folder also holds native DLLs,
        /// which csc rejects as references.
        /// </summary>
        [Test]
        public void ManagedReferences_SkipsNativeDlls()
        {
            string shared = Path.Combine(sources, "shared");
            Directory.CreateDirectory(shared);
            string managed = Path.Combine(shared, "managed.dll");
            File.Copy(typeof(object).Assembly.Location, managed);
            File.WriteAllText(Path.Combine(shared, "native.dll"), "not a PE");

            Assert.That(WorkerBuilder.ManagedReferences(shared), Is.EqualTo(new[] { managed }));
        }

        private string Key()
        {
            return WorkerBuilder.CacheKey(sources, "6000.0.85f2", "/csc");
        }
    }
}
