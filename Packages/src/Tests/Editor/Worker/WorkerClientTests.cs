using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Worker;

namespace UniMutation.Editor.Tests.Worker
{
    public class WorkerClientTests
    {
        private string directory = "";

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "unimutation-client-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(directory, true);
        }

        /// <summary>
        /// The command file the shell reads to restore holds the host and the worker, and reads back as the same
        /// client.
        /// </summary>
        [Test]
        public void CommandFile_RoundTrips()
        {
            string path = Path.Combine(directory, "worker-command.txt");
            WorkerClient client = new WorkerClient("/editor/dotnet", "/project/Library/UniMutation/worker/k/UniMutation.Worker.dll");

            client.WriteCommandFile(path);
            WorkerClient read = WorkerClient.FromCommandFile(path);

            Assert.That(File.ReadAllLines(path), Is.EqualTo(new[] { client.Host, client.Dll }));
            Assert.That(read.Host, Is.EqualTo(client.Host));
            Assert.That(read.Dll, Is.EqualTo(client.Dll));
        }

        /// <summary>
        /// A command file without both lines cannot name the worker.
        /// </summary>
        [TestCase("/editor/dotnet\n")]
        [TestCase("/editor/dotnet\n\n")]
        [TestCase("")]
        public void FromCommandFile_Incomplete_Throws(string text)
        {
            string path = Path.Combine(directory, "worker-command.txt");
            File.WriteAllText(path, text);

            Assert.Throws<InvalidDataException>(() => WorkerClient.FromCommandFile(path));
        }

        /// <summary>
        /// The host and the worker are run by absolute path, so a relative one is rejected.
        /// </summary>
        [TestCase("dotnet", "/worker.dll")]
        [TestCase("/editor/dotnet", "worker.dll")]
        public void New_RelativePath_Throws(string host, string dll)
        {
            Assert.Throws<ArgumentException>(() => new WorkerClient(host, dll));
        }
    }
}
