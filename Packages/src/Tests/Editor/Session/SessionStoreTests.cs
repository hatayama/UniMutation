using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Session
{
    public class SessionStoreTests
    {
        private string directory = "";
        private string path = "";

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "unimutation-store-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "state.json");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(directory, true);
        }

        /// <summary>
        /// Every value of the state, nested records included, comes back after a save and a load, since a relaunched
        /// Editor continues from exactly what the previous one saved.
        /// </summary>
        [Test]
        public void SaveThenLoad_RoundTripsEveryValue()
        {
            SessionStore.Save(path, FullState());

            SessionState loaded = SessionStore.LoadOrNull(path);

            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded.schemaVersion, Is.EqualTo(4));
            Assert.That(loaded.phase, Is.EqualTo(SessionState.Running));
            Assert.That(loaded.targetAssemblies, Is.EqualTo(new[] { "Core", "Game" }));
            Assert.That(loaded.testAssemblies, Is.EqualTo(new[] { "Tests.A", "Tests.B" }));
            Assert.That(loaded.outputDirectory, Is.EqualTo("/reports/run"));
            Assert.That(new[] { loaded.guardSeconds, loaded.runSeconds, loaded.logLimit }, Is.EqualTo(new[] { 3, 30, 500 }));
            Assert.That(loaded.testFilters, Is.EqualTo(new[] { "^Game", "!Slow" }));
            Assert.That(loaded.findUselessTests, Is.True);
            Assert.That(loaded.since, Is.EqualTo("origin/main"));
            Assert.That(loaded.changedFiles, Is.EqualTo(new[] { "A.cs", "B.cs" }));
            Assert.That(loaded.exclude, Is.EqualTo("/Generated/"));
            Assert.That(loaded.switches.Single().assemblyName, Is.EqualTo("Core"));
            Assert.That(loaded.switches.Single().typeName, Is.EqualTo("UniMutation.Generated.MutantSwitch"));
            Assert.That(loaded.plan, Is.EqualTo(new[] { 2, 5, 9 }));
            Assert.That(new[] { loaded.nextIndex, loaded.currentId, loaded.attempt, loaded.baselineTotal }, Is.EqualTo(new[] { 1, 5, 4, 14 }));
            Assert.That(loaded.currentCancelReason, Is.EqualTo(SessionState.CancelRunDeadline));
            Assert.That(loaded.failureReason, Is.EqualTo("reason"));
            Assert.That(loaded.tests.Count, Is.EqualTo(1));
            Assert.That(loaded.tests[0].fullName, Is.EqualTo("T.A"));
            Assert.That(loaded.tests[0].fixture, Is.EqualTo("T"));
            MutantRecordData mutant = loaded.catalog[0];
            Assert.That(
                new[] { mutant.filePath, mutant.relativePath, mutant.mutatorName, mutant.description, mutant.originalText, mutant.replacement, mutant.status, mutant.statusReason, mutant.kind },
                Is.EqualTo(new[] { "/p/A.cs", "A.cs", "Arithmetic", "desc", "a + b", "a - b", "Pending", "why", "Precondition" }));
            Assert.That(
                new[] { mutant.id, mutant.startLine, mutant.startColumn, mutant.endLine, mutant.endColumn },
                Is.EqualTo(new[] { 7, 3, 4, 5, 6 }));
            MutantResultData result = loaded.results[0];
            Assert.That(new[] { result.outcome, result.lastStartedTest, result.guardKind, result.detail }, Is.EqualTo(new[] { "Killed", "T.A", "Loop", "d" }));
            Assert.That(result.failedTests, Is.EqualTo(new[] { "T.A" }));
            Assert.That(result.failedByCheck, Is.EqualTo(new[] { "T.A" }));
            Assert.That(new[] { result.id, result.total, result.passed, result.stoppedBySetUp }, Is.EqualTo(new[] { 7, 14, 13, 2 }));
            Assert.That(result.durationMs, Is.EqualTo(1234L));
            Assert.That(loaded.recorded, Is.EqualTo(8));
            Assert.That(loaded.met[0].test, Is.EqualTo(0));
            Assert.That(loaded.met[0].mutants, Is.EqualTo(new[] { 2, 9 }));
            Assert.That(loaded.stopped, Is.EqualTo(new[] { 5 }));
            Assert.That(loaded.doubtful, Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// No saved state means no session has been prepared yet.
        /// </summary>
        [Test]
        public void LoadOrNull_NoFile_IsNull()
        {
            Assert.That(SessionStore.LoadOrNull(path), Is.Null);
        }

        /// <summary>
        /// A state written by another version of UniMutation cannot be continued safely, so it is rejected instead of
        /// being read with missing or misread values.
        /// </summary>
        [Test]
        public void LoadOrNull_OtherSchemaVersion_Throws()
        {
            SessionState state = FullState();
            state.schemaVersion = 2;
            SessionStore.Save(path, state);

            Assert.Throws<InvalidDataException>(() => SessionStore.LoadOrNull(path));
        }

        /// <summary>
        /// Saving again replaces the earlier state and leaves no temporary file behind.
        /// </summary>
        [Test]
        public void Save_Twice_ReplacesTheState()
        {
            SessionState state = FullState();
            SessionStore.Save(path, state);
            state.nextIndex = 2;

            SessionStore.Save(path, state);

            Assert.That(SessionStore.LoadOrNull(path).nextIndex, Is.EqualTo(2));
            Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { path }));
        }

        /// <summary>
        /// The launcher, which shares no code with the Editor, finds how many results there are and where the reports go by these names.
        /// </summary>
        [Test]
        public void Save_WritesTheFieldsThatTheLauncherReads()
        {
            SessionStore.Save(path, FullState());

            string[] lines = File.ReadAllLines(path);

            Assert.That(lines.Length, Is.EqualTo(1));
            Assert.That(lines[0], Does.Contain("\"recorded\":8,"));
            Assert.That(lines[0], Does.Contain("\"outputDirectory\":\"/reports/run\""));
        }

        private static SessionState FullState()
        {
            return new SessionState
            {
                phase = SessionState.Running,
                targetAssemblies = new[] { "Core", "Game" },
                testAssemblies = new[] { "Tests.A", "Tests.B" },
                outputDirectory = "/reports/run",
                guardSeconds = 3,
                runSeconds = 30,
                logLimit = 500,
                testFilters = new[] { "^Game", "!Slow" },
                findUselessTests = true,
                since = "origin/main",
                changedFiles = new[] { "A.cs", "B.cs" },
                exclude = "/Generated/",
                switches = new[] { new SwitchData { assemblyName = "Core", typeName = "UniMutation.Generated.MutantSwitch" } },
                plan = new List<int> { 2, 5, 9 },
                nextIndex = 1,
                currentId = 5,
                currentCancelReason = SessionState.CancelRunDeadline,
                attempt = 4,
                baselineTotal = 14,
                recorded = 8,
                met = { new MetMutantsData { test = 0, mutants = new[] { 2, 9 } } },
                stopped = { 5 },
                doubtful = { 0 },
                tests = new List<TestRecordData> { new TestRecordData { fullName = "T.A", fixture = "T" } },
                catalog = new List<MutantRecordData>
                {
                    new MutantRecordData
                    {
                        id = 7, filePath = "/p/A.cs", relativePath = "A.cs", mutatorName = "Arithmetic", description = "desc",
                        originalText = "a + b", replacement = "a - b", startLine = 3, startColumn = 4, endLine = 5, endColumn = 6,
                        status = "Pending", statusReason = "why", kind = "Precondition",
                    },
                },
                results = new List<MutantResultData>
                {
                    new MutantResultData
                    {
                        id = 7, outcome = "Killed", failedTests = new[] { "T.A" }, failedByCheck = new[] { "T.A" }, lastStartedTest = "T.A", total = 14, passed = 13,
                        stoppedBySetUp = 2,
                        durationMs = 1234, guardKind = "Loop", detail = "d",
                    },
                },
                failureReason = "reason",
            };
        }
    }
}
