using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Commands
{
    [TestClass]
    public class ProtocolJsonTests
    {
        private string directory = "";

        [TestInitialize]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(directory, true);
        }

        /// <summary>
        /// A prepare request survives a write and a read with every field intact.
        /// </summary>
        [TestMethod]
        public void PrepareRequest_RoundTrips()
        {
            PrepareRequest request = new PrepareRequest
            {
                ProjectRoot = "/p",
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = "/p/Assets/Target",
                        SourceFiles = new[] { "/p/Assets/Target/A.cs", "/p/Assets/Target/B.cs" },
                        Defines = new[] { "UNITY_EDITOR" },
                        References = new[] { "/r/UnityEngine.dll" },
                        LanguageVersion = "9.0",
                        AllowUnsafeCode = true,
                        Analyzers = new[] { "/p/Assets/Analyzers/Generator.dll" },
                        AdditionalFiles = new[] { "/p/Settings/A.txt" },
                    },
                },
                MutatorTypes = new[] { "Arithmetic", "Equality" },
                Since = "origin/main",
                TestFiles = new[] { "/p/Assets/Tests/ATests.cs" },
                Exclude = "/Generated/",
                ExcludeCode = "^Log",
                OnlyMissed = "/p/Library/UniMutation/reports/1",
                DryRun = true,
                SessionDirectory = "/p/Library/UniMutation/session",
                EditorProcessId = 123,
            };

            PrepareRequest read = WriteAndRead(request);

            read.ShouldBeEquivalentTo(request);
        }

        /// <summary>
        /// A prepare response, including its mutant records, survives a write and a read with every field intact.
        /// </summary>
        [TestMethod]
        public void PrepareResponse_RoundTrips()
        {
            PrepareResponse response = new PrepareResponse
            {
                Mutants = new[] { SampleMutant() },
                ModifiedFiles = new[] { "/p/Assets/Target/A.cs" },
                CreatedFiles = new[] { "/p/Assets/Target/UniMutation.MutantSwitch.g.cs" },
                Switches = new[] { new SwitchRecord { AssemblyName = "Target", TypeName = "UniMutation.Generated.MutantSwitch" } },
                Changes = new ChangesRecord
                {
                    Files = new[] { new ChangedFileRecord { RelativePath = "Assets/Target/A.cs", Lines = new[] { new LineRangeRecord { Start = 2, End = 5 } } } },
                    OutsideTargets = new[] { "Assets/Other/B.cs" },
                    OutsideFolders = new[] { new FolderRecord { Path = "Assets/Other", Files = 1 } },
                },
                Missed = new MissedRecord { Earlier = 3, CannotRun = 1, NotFound = new[] { SampleMutant() } },
            };

            PrepareResponse read = WriteAndRead(response);

            read.ShouldBeEquivalentTo(response);
        }

        /// <summary>
        /// A report input, including results and tests, survives a write and a read with every field intact.
        /// </summary>
        [TestMethod]
        public void ReportInput_RoundTrips()
        {
            ReportInput input = new ReportInput
            {
                ProjectRoot = "/p",
                TargetAssemblies = new[] { "Target" },
                UnityVersion = "6000.0.85f2",
                FrameworkVersion = "0.1.0",
                TestFilters = new[] { "^Game", "!Slow" },
                Since = "origin/main",
                Changes = new ChangesRecord
                {
                    Files = new[] { new ChangedFileRecord { RelativePath = "Assets/Target/A.cs", Lines = new[] { new LineRangeRecord { Start = 2, End = 5 } } } },
                    OutsideTargets = new[] { "Assets/Other/B.cs" },
                    OutsideFolders = new[] { new FolderRecord { Path = "Assets/Other", Files = 1 } },
                },
                Exclude = "/Generated/",
                ExcludeCode = "^Log",
                OnlyMissed = "/p/Library/UniMutation/reports/1",
                Missed = new MissedRecord { Earlier = 3, CannotRun = 1, NotFound = new[] { SampleMutant() } },
                FindUselessTests = true,
                Mutants = new[] { SampleMutant() },
                Results = new[]
                {
                    new MutantResultRecord
                    {
                        Id = 3,
                        Outcome = "TimeoutGuard",
                        FailedTests = new[] { "Tests.A", "Tests.B" },
                        LastStartedTest = "Tests.B",
                        Total = 5,
                        Passed = 3,
                        DurationMs = 1234567890123,
                        GuardKind = "Loop",
                        Detail = "guard fired",
                    },
                },
                Tests = new[] { new TestRecord { FullName = "Tests.A", Fixture = "Tests", Method = "A", FailedWithoutMutants = true, Reached = 4, Tried = 2, LoadsAsset = true, MostCalled = "Game" } },
            };

            ReportInput read = WriteAndRead(input);

            read.ShouldBeEquivalentTo(input);
        }

        /// <summary>
        /// Property names are camelCase, because the editor reads the same files into fields with those names.
        /// </summary>
        [TestMethod]
        public void Write_UsesCamelCaseNames()
        {
            string path = Path.Combine(directory, "request.json");

            ProtocolJson.Write(path, new PrepareRequest { ProjectRoot = "/p", DryRun = true });

            string text = File.ReadAllText(path);
            text.ShouldContain("\"projectRoot\":\"/p\"");
            text.ShouldContain("\"dryRun\":true");
            text.ShouldContain("\"targets\":[]");
        }

        /// <summary>
        /// Fields missing from the file keep their defaults instead of becoming null: strings are empty, arrays are
        /// empty, and the unknown test counts are -1.
        /// </summary>
        [TestMethod]
        public void Read_MissingFields_KeepDefaults()
        {
            string path = Path.Combine(directory, "result.json");
            File.WriteAllText(path, "{\"id\":1}");

            MutantResultRecord read = ProtocolJson.Read<MutantResultRecord>(path);

            read.Id.ShouldBe(1);
            read.Outcome.ShouldBe("");
            read.FailedTests.ShouldBeEmpty();
            read.Total.ShouldBe(-1);
            read.Passed.ShouldBe(-1);
        }

        /// <summary>
        /// Writing replaces an existing file and leaves no temporary file behind.
        /// </summary>
        [TestMethod]
        public void Write_ReplacesExistingFile()
        {
            string path = Path.Combine(directory, "response.json");
            File.WriteAllText(path, "old");

            ProtocolJson.Write(path, new TestRecord { FullName = "Tests.A", Fixture = "Tests" });

            ProtocolJson.Read<TestRecord>(path).FullName.ShouldBe("Tests.A");
            Directory.GetFiles(directory).ShouldBe(new[] { path });
        }

        /// <summary>
        /// A file whose content is the JSON literal null is rejected instead of returning null.
        /// </summary>
        [TestMethod]
        public void Read_NullDocument_Throws()
        {
            string path = Path.Combine(directory, "null.json");
            File.WriteAllText(path, "null");

            Should.Throw<InvalidDataException>(() => ProtocolJson.Read<TestRecord>(path));
        }

        private T WriteAndRead<T>(T value)
        {
            string path = Path.Combine(directory, "value.json");
            ProtocolJson.Write(path, value);
            return ProtocolJson.Read<T>(path);
        }

        private static MutantRecord SampleMutant()
        {
            return new MutantRecord
            {
                Id = 7,
                FilePath = "/p/Assets/Target/A.cs",
                RelativePath = "Assets/Target/A.cs",
                MutatorName = "Equality",
                Description = "Less than mutation",
                OriginalText = "a < b",
                Replacement = "a <= b",
                StartLine = 10,
                StartColumn = 16,
                EndLine = 10,
                EndColumn = 21,
                Status = "Pending",
                StatusReason = "",
                Kind = "Precondition",
            };
        }
    }
}
