using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Worker;
using UnityEditor;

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
        /// which csc rejects as references, and a file that is not a PE image at all is no reference either.
        /// </summary>
        [Test]
        public void ManagedReferences_SkipsNativeDlls()
        {
            string shared = Path.Combine(sources, "shared");
            Directory.CreateDirectory(shared);
            string managed = Path.Combine(shared, "managed.dll");
            File.Copy(typeof(object).Assembly.Location, managed);
            File.WriteAllBytes(Path.Combine(shared, "native.dll"), NativePeImage());
            File.WriteAllText(Path.Combine(shared, "text.dll"), "not a PE");

            Assert.That(WorkerBuilder.ManagedReferences(shared), Is.EqualTo(new[] { managed }));
        }

        /// <summary>
        /// The assemblies of the runtime the Editor ships are all references, although some Editors cannot load them
        /// themselves: Unity 6000.3 rejects the ReadyToRun images of the .NET 6 shared framework.
        /// </summary>
        [Test]
        public void ManagedReferences_EditorsOwnRuntime_KeepsItsAssemblies()
        {
            string shared = WorkerLayout.Locate(EditorApplication.applicationContentsPath).SharedFrameworkDirectory;

            IReadOnlyList<string> references = WorkerBuilder.ManagedReferences(shared);

            Assert.That(references, Has.Member(Path.Combine(shared, "System.Runtime.dll")));
            Assert.That(references, Has.Member(Path.Combine(shared, "System.Collections.Immutable.dll")));
        }

        // A 64-bit PE image laid out like a native DLL: it has an import table, a resource table and an import address
        // table, but no CLI header. The other directories are filled in so only the CLI header tells it from an assembly.
        private static byte[] NativePeImage()
        {
            const int peOffset = 0x80;
            const int optionalHeader = peOffset + 24;
            const int directories = optionalHeader + 112;
            byte[] image = new byte[512];
            image[0] = (byte)'M';
            image[1] = (byte)'Z';
            image[0x3C] = peOffset;
            image[peOffset] = (byte)'P';
            image[peOffset + 1] = (byte)'E';
            image[peOffset + 4] = 0x64;
            image[peOffset + 5] = 0x86;
            image[peOffset + 20] = 240;
            image[optionalHeader] = 0x0B;
            image[optionalHeader + 1] = 0x02;
            image[optionalHeader + 108] = 16;
            foreach (int directory in new[] { 1, 2, 12 })
            {
                // An address of 0x1000 times the directory number and a size of 0x40, as little-endian 32-bit values.
                image[directories + directory * 8 + 1] = (byte)(0x10 * directory);
                image[directories + directory * 8 + 4] = 0x40;
            }

            return image;
        }

        private string Key()
        {
            return WorkerBuilder.CacheKey(sources, "6000.0.85f2", "/csc");
        }
    }
}
