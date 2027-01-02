using System;
using System.Diagnostics;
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
            response.Switches.ShouldHaveSingleItem().TypeName.ShouldBe(new SwitchSource(1).TypeName);
            response.Switches[0].AssemblyName.ShouldBe("Target");
            string[] catalog = File.ReadAllLines(Path.Combine(projectRoot, "response.tsv"));
            catalog.Length.ShouldBe(response.Mutants.Length + 1);
            catalog[0].ShouldStartWith("id\trelativePath\t");
            File.ReadAllText(sourcePath).ShouldBe(Source);
            File.Exists(Path.Combine(targetDirectory, SwitchSource.FileName)).ShouldBeFalse();
        }

        /// <summary>
        /// A prepare that is not a dry run writes the mutants and the switch into the project and returns 0, and restore
        /// with the session's manifest puts the project back and returns 0.
        /// </summary>
        [TestMethod]
        public void Prepare_ThenRestore_RoundTripsProject()
        {
            ProtocolJson.Write(requestPath, Request(false));

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.Success, error.ToString());
            File.ReadAllText(sourcePath).ShouldContain("MutantSwitch.Is(");
            File.Exists(SwitchPath()).ShouldBeTrue();
            ProtocolJson.Read<PrepareResponse>(responsePath).Mutants.ShouldNotBeEmpty();

            Execute("restore", ManifestPath()).ShouldBe(WorkerExitCodes.Success, error.ToString());
            output.ToString().Trim().ShouldBe("restored");
            File.ReadAllText(sourcePath).ShouldBe(Source);
            File.Exists(SwitchPath()).ShouldBeFalse();
            File.Exists(ManifestPath()).ShouldBeFalse();
        }

        /// <summary>
        /// A prepare with two targets mutates both in one session, and one restore puts both back.
        /// </summary>
        [TestMethod]
        public void Prepare_TwoTargets_AreRestoredTogether()
        {
            string otherDirectory = Path.Combine(projectRoot, "Assets", "Other");
            Directory.CreateDirectory(otherDirectory);
            string otherSource = Path.Combine(otherDirectory, "B.cs");
            File.WriteAllText(otherSource, "class B { int M(int a) { return a - 1; } }");
            string[] before = Directory.GetFiles(Path.Combine(projectRoot, "Assets"), "*", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();
            PrepareRequest request = Request(false);
            PrepareTarget other = Request(false).Targets[0];
            other.AssemblyName = "Other";
            other.AsmdefDirectory = otherDirectory;
            other.SourceFiles = new[] { otherSource };
            request.Targets = request.Targets.Append(other).ToArray();
            ProtocolJson.Write(requestPath, request);

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.Success, error.ToString());

            PrepareResponse response = ProtocolJson.Read<PrepareResponse>(responsePath);
            response.Switches.Select(added => added.AssemblyName).ShouldBe(new[] { "Target", "Other" });
            response.CreatedFiles.All(File.Exists).ShouldBeTrue();
            File.ReadAllText(sourcePath).ShouldContain("MutantSwitch.Is(");
            File.ReadAllText(otherSource).ShouldContain("MutantSwitch.Is(");

            Execute("restore", ManifestPath()).ShouldBe(WorkerExitCodes.Success, error.ToString());

            File.ReadAllText(sourcePath).ShouldBe(Source);
            File.ReadAllText(otherSource).ShouldBe("class B { int M(int a) { return a - 1; } }");
            Directory.GetFiles(Path.Combine(projectRoot, "Assets"), "*", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal).ShouldBe(before);
        }

        /// <summary>
        /// A second prepare before the first session is restored stops with its own exit code before generating, so it
        /// neither reads the mutated sources nor trips over the switch file the first session left.
        /// </summary>
        [TestMethod]
        public void Prepare_EarlierSessionNotRestored_IsManifestExists()
        {
            ProtocolJson.Write(requestPath, Request(false));
            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.Success, error.ToString());
            string mutated = File.ReadAllText(sourcePath);

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.ManifestExists);
            error.ToString().ShouldContain(ManifestPath());
            File.ReadAllText(sourcePath).ShouldBe(mutated);
        }

        /// <summary>
        /// When no mutant would run, the response is still written but nothing in the project is touched, and the exit
        /// code says so.
        /// </summary>
        [TestMethod]
        public void Prepare_NoPendingMutants_IsNoMutantsWithoutWriting()
        {
            File.WriteAllText(sourcePath, "class A { void M() { } }");
            ProtocolJson.Write(requestPath, Request(false));

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.NoMutants);
            ProtocolJson.Read<PrepareResponse>(responsePath).Mutants.ShouldBeEmpty();
            File.Exists(SwitchPath()).ShouldBeFalse();
            File.Exists(ManifestPath()).ShouldBeFalse();
        }

        /// <summary>
        /// Mutants that exist but would not run (here one in a static readonly initializer, which is ignored) count as
        /// no mutants: nothing is written and the exit code says so.
        /// </summary>
        [TestMethod]
        public void Prepare_OnlyMutantsThatWouldNotRun_IsNoMutantsWithoutWriting()
        {
            File.WriteAllText(sourcePath, "class A { static readonly int Limit = 1 + 2; }");
            ProtocolJson.Write(requestPath, Request(false));

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.NoMutants);
            MutantRecord[] mutants = ProtocolJson.Read<PrepareResponse>(responsePath).Mutants;
            mutants.ShouldNotBeEmpty();
            mutants.ShouldAllBe(mutant => mutant.Status != "Pending");
            File.ReadAllText(sourcePath).ShouldBe("class A { static readonly int Limit = 1 + 2; }");
            File.Exists(SwitchPath()).ShouldBeFalse();
            File.Exists(ManifestPath()).ShouldBeFalse();
        }

        /// <summary>
        /// When the Editor has died while the mutants were made, the project stays as it is: nobody waits for the mutants any more,
        /// and nobody would put the files back.
        /// </summary>
        [TestMethod]
        public void Prepare_EditorIsGone_ChangesNothing()
        {
            PrepareRequest request = Request(false);
            request.EditorProcessId = IdOfAnEndedProcess();
            ProtocolJson.Write(requestPath, request);

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.EditorGone);

            error.ToString().ShouldContain("the Editor");
            File.ReadAllText(sourcePath).ShouldBe(Source);
            File.Exists(SwitchPath()).ShouldBeFalse();
            File.Exists(ManifestPath()).ShouldBeFalse();
            File.Exists(responsePath).ShouldBeFalse();
        }

        /// <summary>
        /// A request to change files has to name its Editor, or the worker could not tell when that one is gone.
        /// </summary>
        [TestMethod]
        public void Prepare_RequestWithoutItsEditor_IsInvalidInput()
        {
            PrepareRequest request = Request(false);
            request.EditorProcessId = 0;
            ProtocolJson.Write(requestPath, request);

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.InvalidInput);

            File.ReadAllText(sourcePath).ShouldBe(Source);
            File.Exists(ManifestPath()).ShouldBeFalse();
        }

        /// <summary>
        /// A manifest path that is not absolute is invalid input rather than "nothing to restore".
        /// </summary>
        [TestMethod]
        public void Restore_RelativeManifestPath_IsInvalidInput()
        {
            Execute("restore", "Library/UniMutation/session/manifest.json").ShouldBe(WorkerExitCodes.InvalidInput);
            error.ToString().ShouldContain("Library/UniMutation/session/manifest.json");
        }

        /// <summary>
        /// A source edited after the mutants were written is left alone by restore, which names it and its backup and
        /// returns the conflict exit code.
        /// </summary>
        [TestMethod]
        public void Restore_EditedSource_IsRestoreConflict()
        {
            ProtocolJson.Write(requestPath, Request(false));
            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.Success, error.ToString());
            File.WriteAllText(sourcePath, "class A { }");

            Execute("restore", ManifestPath()).ShouldBe(WorkerExitCodes.RestoreConflict);
            error.ToString().ShouldContain(sourcePath);
            error.ToString().ShouldContain(Path.Combine(SessionDirectory(), "backup", "0000.bak"));
            File.ReadAllText(sourcePath).ShouldBe("class A { }");
        }

        /// <summary>
        /// Restore without a manifest has nothing to do and succeeds.
        /// </summary>
        [TestMethod]
        public void Restore_NoManifest_IsSuccess()
        {
            Execute("restore", ManifestPath()).ShouldBe(WorkerExitCodes.Success);
            output.ToString().Trim().ShouldBe("nothing to restore");
        }

        /// <summary>
        /// A manifest that cannot be read is invalid input, named on the error output.
        /// </summary>
        [TestMethod]
        public void Restore_UnreadableManifest_IsInvalidInput()
        {
            Directory.CreateDirectory(SessionDirectory());
            File.WriteAllText(ManifestPath(), "not json");

            Execute("restore", ManifestPath()).ShouldBe(WorkerExitCodes.InvalidInput);
            error.ToString().ShouldContain(ManifestPath());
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
            request.MutatorTypes = new[] { "Regex" };
            ProtocolJson.Write(requestPath, request);

            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.InvalidInput);
            error.ToString().ShouldContain("Regex");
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
        /// A report written right after a prepare, before the restore, returns 0 and writes the four reports into an
        /// output folder that did not exist, showing the rewritten source with its original text.
        /// </summary>
        [TestMethod]
        public void Report_AfterPrepare_WritesFourReports()
        {
            ProtocolJson.Write(requestPath, Request(false));
            Execute("prepare", requestPath, responsePath).ShouldBe(WorkerExitCodes.Success, error.ToString());
            MutantRecord[] mutants = ProtocolJson.Read<PrepareResponse>(responsePath).Mutants;
            MutantRecord ran = mutants.First(mutant => mutant.Status == MutantRecords.Pending);
            string inputPath = Path.Combine(projectRoot, "report-input.json");
            ProtocolJson.Write(inputPath, new ReportInput
            {
                ProjectRoot = projectRoot,
                TargetAssemblies = new[] { "Target" },
                Mutants = mutants,
                Results = new[] { new MutantResultRecord { Id = ran.Id, Outcome = "Survived" } },
            });
            string outputDirectory = Path.Combine(projectRoot, "Library", "UniMutation", "reports", "run");

            int exitCode = Execute("report", inputPath, ManifestPath(), outputDirectory);

            exitCode.ShouldBe(WorkerExitCodes.Success, error.ToString());
            Directory.GetFiles(outputDirectory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal)
                .ShouldBe(new[] { "mutation-report.html", "mutation-report.json", "outcomes.tsv", "summary.md" });
            File.ReadAllText(Path.Combine(outputDirectory, "mutation-report.json")).ShouldContain("\"source\": \"" + Source + "\"");
        }

        /// <summary>
        /// A report input that is not JSON, results that contradict the mutants, or a relative manifest path are invalid
        /// input, and no report is written.
        /// </summary>
        [TestMethod]
        [DataRow("not json", true)]
        [DataRow("{\"mutants\":[],\"results\":[{\"id\":7,\"outcome\":\"Survived\"}]}", true)]
        [DataRow("{}", false)]
        public void Report_InvalidInput_IsInvalidInput(string inputJson, bool absoluteManifestPath)
        {
            string inputPath = Path.Combine(projectRoot, "report-input.json");
            File.WriteAllText(inputPath, inputJson);
            string manifestPath = absoluteManifestPath ? ManifestPath() : "manifest.json";
            string outputDirectory = Path.Combine(projectRoot, "reports");

            Execute("report", inputPath, manifestPath, outputDirectory).ShouldBe(WorkerExitCodes.InvalidInput);

            error.ToString().ShouldNotBeEmpty();
            Directory.Exists(outputDirectory).ShouldBeFalse();
        }

        /// <summary>
        /// --version prints the worker version and succeeds.
        /// </summary>
        [TestMethod]
        public void Version_PrintsVersion()
        {
            Execute("--version").ShouldBe(WorkerExitCodes.Success);
            output.ToString().Trim().ShouldBe("0.10.0");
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
        [DataRow(new[] { "restore" })]
        [DataRow(new[] { "restore", "a", "b" })]
        [DataRow(new[] { "report", "a", "b" })]
        [DataRow(new[] { "report", "a", "b", "c", "d" })]
        public void Execute_WrongArguments_IsUsage(string[] args)
        {
            Execute(args).ShouldBe(WorkerExitCodes.Usage);
            error.ToString().ShouldContain("usage");
        }

        private int Execute(params string[] args)
        {
            return WorkerCommands.Execute(args, output, error);
        }

        private static int IdOfAnEndedProcess()
        {
            ProcessStartInfo startInfo = new ProcessStartInfo("dotnet", "--version") { UseShellExecute = false, RedirectStandardOutput = true };
            using Process process = Process.Start(startInfo)!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.Id;
        }

        private string SessionDirectory()
        {
            return Path.Combine(projectRoot, "Library", "UniMutation", "session");
        }

        private string ManifestPath()
        {
            return Path.Combine(SessionDirectory(), "manifest.json");
        }

        private string SwitchPath()
        {
            return Path.Combine(targetDirectory, SwitchSource.FileName);
        }

        private PrepareRequest Request(bool dryRun)
        {
            return new PrepareRequest
            {
                ProjectRoot = projectRoot,
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = targetDirectory,
                        SourceFiles = new[] { sourcePath },
                        References = TestCompilation.ReferencePaths().ToArray(),
                        LanguageVersion = "9.0",
                    },
                },
                MutatorTypes = new[] { "Arithmetic", "Equality", "Logical", "Boolean" },
                DryRun = dryRun,
                SessionDirectory = SessionDirectory(),
                EditorProcessId = Environment.ProcessId,
            };
        }
    }
}
