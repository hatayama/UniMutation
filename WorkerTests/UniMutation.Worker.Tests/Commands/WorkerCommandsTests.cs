using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Tests.Generation;

namespace UniMutation.Worker.Tests.Commands
{
    [TestClass]
    public class WorkerCommandsTests
    {
        private const string Source = "class A { int M(int a) { return a + 1; } }";

        private string projectRoot = "";
        private string targetDirectory = "";
        private string sourcePath = "";
        private string requestPath = "";
        private string responsePath = "";
        private StringWriter output = new StringWriter();
        private StringWriter error = new StringWriter();

        [TestInitialize]
        public void SetUp()
        {
            projectRoot = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            targetDirectory = Path.Combine(projectRoot, "Assets", "Target");
            Directory.CreateDirectory(targetDirectory);
            sourcePath = Path.Combine(targetDirectory, "A.cs");
            File.WriteAllText(sourcePath, Source);
            requestPath = Path.Combine(projectRoot, "request.json");
            responsePath = Path.Combine(projectRoot, "response.json");
            output = new StringWriter();
            error = new StringWriter();
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(projectRoot, true);
        }

        /// <summary>
        /// A dry-run prepare returns 0 and writes the response and the catalog TSV next to it, listing the files it
        /// would change and create, without touching the sources or creating the switch.
        /// </summary>
        [TestMethod]
        public void Prepare_DryRun_WritesResponseAndCatalogOnly()
        {
            ProtocolJson.Write(requestPath, Request(true));

            int exitCode = Execute("prepare", requestPath, responsePath);

            exitCode.ShouldBe(WorkerExitCodes.Success, error.ToString());
            PrepareResponse response = ProtocolJson.Read<PrepareResponse>(responsePath);
            response.Mutants.ShouldNotBeEmpty();
            response.ModifiedFiles.ShouldBe(new[] { sourcePath });
            response.CreatedFiles.ShouldBe(new[] { Path.Combine(targetDirectory, SwitchSource.FileName) });
            response.SwitchTypeName.ShouldBe(SwitchSource.TypeName);
            string[] catalog = File.ReadAllLines(Path.Combine(projectRoot, "response.tsv"));
            catalog.Length.ShouldBe(response.Mutants.Length + 1);
            catalog[0].ShouldStartWith("id\trelativePath\t");
            File.ReadAllText(sourcePath).ShouldBe(Source);
            File.Exists(Path.Combine(targetDirectory, SwitchSource.FileName)).ShouldBeFalse();
        }

        /// <summary>
        /// Writing the mutants into the project is not available yet, so a request that is not a dry run is refused
        /// before anything is generated or written.
        /// </summary>
        [TestMethod]
        public void Prepare_NotDryRun_IsInvalidInput()
        {
            ProtocolJson.Write(requestPath, Request(false));

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.InvalidInput);
            File.Exists(responsePath).ShouldBeFalse();
            File.ReadAllText(sourcePath).ShouldBe(Source);
        }

        /// <summary>
        /// Sources that do not compile before mutation give their own exit code and the compiler errors on the
        /// error output.
        /// </summary>
        [TestMethod]
        public void Prepare_OriginalDoesNotCompile_ReportsErrors()
        {
            File.WriteAllText(sourcePath, "class A { int M() { return missingName; } }");
            ProtocolJson.Write(requestPath, Request(true));

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.OriginalDoesNotCompile);
            error.ToString().ShouldContain("missingName");
            File.Exists(responsePath).ShouldBeFalse();
        }

        /// <summary>
        /// A request the generation cannot carry out (a missing source) is invalid input, with the reason on the
        /// error output.
        /// </summary>
        [TestMethod]
        public void Prepare_RequestNamesMissingFile_IsInvalidInput()
        {
            File.Delete(sourcePath);
            ProtocolJson.Write(requestPath, Request(true));

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.InvalidInput);
            error.ToString().ShouldContain("A.cs");
        }

        /// <summary>
        /// An unsupported mutator type is invalid input.
        /// </summary>
        [TestMethod]
        public void Prepare_UnsupportedMutatorType_IsInvalidInput()
        {
            PrepareRequest request = Request(true);
            request.MutatorTypes = new[] { "Bitwise" };
            ProtocolJson.Write(requestPath, request);

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.InvalidInput);
            error.ToString().ShouldContain("Bitwise");
        }

        /// <summary>
        /// A request file that is not valid JSON is invalid input, not a crash.
        /// </summary>
        [TestMethod]
        public void Prepare_RequestIsNotJson_IsInvalidInput()
        {
            File.WriteAllText(requestPath, "not json");

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.InvalidInput);
            error.ToString().ShouldNotBeEmpty();
        }

        /// <summary>
        /// --version prints the worker version and succeeds.
        /// </summary>
        [TestMethod]
        public void Version_PrintsVersion()
        {
            Execute("--version").ShouldBe(WorkerExitCodes.Success);
            output.ToString().Trim().ShouldBe("0.1.0");
        }

        /// <summary>
        /// No command, an unknown command, or the wrong number of arguments is a usage error.
        /// </summary>
        [TestMethod]
        [DataRow(new string[0])]
        [DataRow(new[] { "unknown" })]
        [DataRow(new[] { "prepare", "only-one" })]
        [DataRow(new[] { "prepare", "a", "b", "c" })]
        [DataRow(new[] { "--version", "extra" })]
        public void Execute_WrongArguments_IsUsage(string[] args)
        {
            Execute(args).ShouldBe(WorkerExitCodes.Usage);
            error.ToString().ShouldContain("usage");
        }

        private int Execute(params string[] args)
        {
            return WorkerCommands.Execute(args, output, error);
        }

        private PrepareRequest Request(bool dryRun)
        {
            return new PrepareRequest
            {
                ProjectRoot = projectRoot,
                AssemblyName = "Target",
                AsmdefDirectory = targetDirectory,
                SourceFiles = new[] { sourcePath },
                References = TestCompilation.ReferencePaths().ToArray(),
                LanguageVersion = "9.0",
                MutatorTypes = new[] { "Arithmetic", "Equality", "Logical", "Boolean" },
                DryRun = dryRun,
                SessionDirectory = Path.Combine(projectRoot, "Library", "UniMutation", "session"),
            };
        }
    }
}
