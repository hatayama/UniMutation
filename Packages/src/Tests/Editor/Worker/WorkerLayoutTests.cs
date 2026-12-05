using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Worker;

namespace UniMutation.Editor.Tests.Worker
{
    public class WorkerLayoutTests
    {
        private const string Net6Config = "{\"runtimeOptions\":{\"tfm\":\"net6.0\",\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"6.0.0\"}}}";
        private const string Net8Config = "{\"runtimeOptions\":{\"tfm\":\"net8.0\",\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"8.0.0\"}}}";
        private const string Net10Config = "{\"runtimeOptions\":{\"tfm\":\"net10.0\",\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"10.0.0\"}}}";

        private string contents = "";

        [SetUp]
        public void SetUp()
        {
            contents = Path.Combine(Path.GetTempPath(), "unimutation-layout-" + Guid.NewGuid().ToString("N"), "Contents");
            Directory.CreateDirectory(contents);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(Path.GetDirectoryName(contents), true);
        }

        /// <summary>
        /// Unity 2022.3 and 6000.0 keep csc in Contents/DotNetSdkRoslyn and its runtime in Contents/NetCoreRuntime.
        /// </summary>
        [Test]
        public void Locate_Unity2022_3And6000_0Layout()
        {
            Compiler("DotNetSdkRoslyn", Net6Config);
            Runtime("NetCoreRuntime", "6.0.21");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.CompilerDirectory, Is.EqualTo(At("DotNetSdkRoslyn")));
            Assert.That(layout.CscDll, Is.EqualTo(At("DotNetSdkRoslyn/csc.dll")));
            Assert.That(layout.RuntimeConfigPath, Is.EqualTo(At("DotNetSdkRoslyn/csc.runtimeconfig.json")));
            Assert.That(layout.Host, Is.EqualTo(At("NetCoreRuntime/dotnet")));
            Assert.That(layout.SharedFrameworkDirectory, Is.EqualTo(At("NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21")));
        }

        /// <summary>
        /// Unity 6000.3 keeps the same folders under Contents/Resources/Scripting.
        /// </summary>
        [Test]
        public void Locate_Unity6000_3Layout()
        {
            Compiler("Resources/Scripting/DotNetSdkRoslyn", Net6Config);
            Runtime("Resources/Scripting/NetCoreRuntime", "6.0.21");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.CscDll, Is.EqualTo(At("Resources/Scripting/DotNetSdkRoslyn/csc.dll")));
            Assert.That(layout.Host, Is.EqualTo(At("Resources/Scripting/NetCoreRuntime/dotnet")));
            Assert.That(layout.SharedFrameworkDirectory, Is.EqualTo(At("Resources/Scripting/NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21")));
        }

        /// <summary>
        /// Unity 6000.5 keeps csc inside the SDK's Roslyn/bincore and still runs it on NetCoreRuntime.
        /// </summary>
        [Test]
        public void Locate_Unity6000_5Layout()
        {
            Compiler("Resources/Scripting/DotNetSdk/sdk/8.0.318/Roslyn/bincore", Net8Config);
            Runtime("Resources/Scripting/NetCoreRuntime", "8.0.21");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.CscDll, Is.EqualTo(At("Resources/Scripting/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll")));
            Assert.That(layout.Host, Is.EqualTo(At("Resources/Scripting/NetCoreRuntime/dotnet")));
        }

        /// <summary>
        /// When NetCoreRuntime has only another major version than csc needs, the SDK's own host is used.
        /// </summary>
        [Test]
        public void Locate_FallsBackToDotNetSdkHost()
        {
            Compiler("Resources/Scripting/DotNetSdk/sdk/10.0.301/Roslyn/bincore", Net10Config);
            Runtime("Resources/Scripting/NetCoreRuntime", "8.0.21");
            Runtime("Resources/Scripting/DotNetSdk", "10.0.9");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.Host, Is.EqualTo(At("Resources/Scripting/DotNetSdk/dotnet")));
            Assert.That(layout.SharedFrameworkDirectory, Is.EqualTo(At("Resources/Scripting/DotNetSdk/shared/Microsoft.NETCore.App/10.0.9")));
        }

        /// <summary>
        /// Without a NetCoreRuntime folder at all, the SDK's own host is used.
        /// </summary>
        [Test]
        public void Locate_NoNetCoreRuntimeFolder_UsesDotNetSdkHost()
        {
            Compiler("Resources/Scripting/DotNetSdk/sdk/10.0.303/Roslyn/bincore", Net10Config);
            Runtime("Resources/Scripting/DotNetSdk", "10.0.11");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.Host, Is.EqualTo(At("Resources/Scripting/DotNetSdk/dotnet")));
        }

        /// <summary>
        /// A runtime config listing its frameworks in an array is read from the first entry.
        /// </summary>
        [Test]
        public void Locate_ReadsFrameworksArray()
        {
            Compiler("DotNetSdkRoslyn", "{\"runtimeOptions\":{\"frameworks\":[{\"name\":\"Microsoft.NETCore.App\",\"version\":\"8.0.0\"}]}}");
            Runtime("NetCoreRuntime", "6.0.21");
            Runtime("NetCoreRuntime", "8.0.21");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.SharedFrameworkDirectory, Is.EqualTo(At("NetCoreRuntime/shared/Microsoft.NETCore.App/8.0.21")));
        }

        /// <summary>
        /// A runtime config that is missing, not JSON, or names no framework version cannot tell which runtime csc
        /// needs.
        /// </summary>
        [TestCase(null)]
        [TestCase("not json")]
        [TestCase("{\"runtimeOptions\":{\"tfm\":\"net6.0\"}}")]
        public void Locate_BadRuntimeConfig_Throws(string config)
        {
            Compiler("DotNetSdkRoslyn", config);
            Runtime("NetCoreRuntime", "6.0.21");

            Assert.Throws<WorkerLocateException>(() => WorkerLayout.Locate(contents));
        }

        /// <summary>
        /// Of several SDKs with csc, the highest version wins, compared as numbers (10.0.301 above 8.0.318).
        /// </summary>
        [Test]
        public void Locate_PicksHighestSdkNumerically()
        {
            Compiler("DotNetSdk/sdk/8.0.318/Roslyn/bincore", Net8Config);
            Compiler("DotNetSdk/sdk/10.0.301/Roslyn/bincore", Net10Config);
            Runtime("DotNetSdk", "10.0.9");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.CscDll, Is.EqualTo(At("DotNetSdk/sdk/10.0.301/Roslyn/bincore/csc.dll")));
        }

        /// <summary>
        /// An Editor without csc cannot build the worker.
        /// </summary>
        [Test]
        public void Locate_NoCompiler_Throws()
        {
            Runtime("NetCoreRuntime", "6.0.21");

            Assert.Throws<WorkerLocateException>(() => WorkerLayout.Locate(contents));
        }

        /// <summary>
        /// A csc without a runtime of its major version anywhere cannot run.
        /// </summary>
        [Test]
        public void Locate_NoMatchingRuntime_Throws()
        {
            Compiler("DotNetSdkRoslyn", Net8Config);
            Runtime("NetCoreRuntime", "6.0.21");

            Assert.Throws<WorkerLocateException>(() => WorkerLayout.Locate(contents));
        }

        /// <summary>
        /// Of two runtimes with the same major version, the highest patch wins, compared as numbers (8.0.21 above
        /// 8.0.3).
        /// </summary>
        [Test]
        public void Locate_PicksHighestPatchNumerically()
        {
            Compiler("DotNetSdkRoslyn", Net8Config);
            Runtime("NetCoreRuntime", "8.0.3");
            Runtime("NetCoreRuntime", "8.0.21");

            WorkerLayout layout = WorkerLayout.Locate(contents);

            Assert.That(layout.SharedFrameworkDirectory, Is.EqualTo(At("NetCoreRuntime/shared/Microsoft.NETCore.App/8.0.21")));
        }

        // Places csc.dll and, unless config is null, its runtime config in the folder.
        private void Compiler(string directory, string config)
        {
            Touch(directory + "/csc.dll");
            if (config != null)
            {
                File.WriteAllText(At(directory + "/csc.runtimeconfig.json"), config);
            }
        }

        // Places a dotnet host and one shared framework version under the folder.
        private void Runtime(string directory, string version)
        {
            Touch(directory + "/dotnet");
            Directory.CreateDirectory(At(directory + "/shared/Microsoft.NETCore.App/" + version));
        }

        private void Touch(string relativePath)
        {
            string path = At(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "");
        }

        private string At(string relativePath)
        {
            return Path.Combine(contents, relativePath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
