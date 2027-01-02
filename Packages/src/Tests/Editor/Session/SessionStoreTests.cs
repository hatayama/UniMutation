using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;
using UnityEngine;
using SessionState = UniMutation.Editor.Session.SessionState;

namespace UniMutation.Editor.Tests.Session
{
    public class SessionStoreTests
    {
        private SessionPaths paths;

        [SetUp]
        public void SetUp()
        {
            paths = new SessionPaths(Path.Combine(Path.GetTempPath(), "unimutation-store-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(paths.SessionDirectory);
            WriteResponse();
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(paths.ProjectRoot, true);
        }

        /// <summary>
        /// Every value of the state, nested records included, comes back after a save and a load, since a relaunched
        /// Editor continues from exactly what the previous one saved.
        /// </summary>
        [Test]
        public void SaveThenLoad_RoundTripsEveryValue()
        {
            SessionStore.Save(paths, FullState());

            SessionState loaded = SessionStore.LoadOrNull(paths);

            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded.schemaVersion, Is.EqualTo(6));
            Assert.That(loaded.phase, Is.EqualTo(SessionState.Running));
            Assert.That(loaded.targetAssemblies, Is.EqualTo(new[] { "Core", "Game" }));
            Assert.That(loaded.testAssemblies, Is.EqualTo(new[] { "Tests.A", "Tests.B" }));
            Assert.That(loaded.outputDirectory, Is.EqualTo("/reports/run"));
            Assert.That(new[] { loaded.guardSeconds, loaded.runSeconds, loaded.logLimit }, Is.EqualTo(new[] { 3, 30, 500 }));
            Assert.That(loaded.testFilters, Is.EqualTo(new[] { "^Game", "!Slow" }));
            Assert.That(loaded.findUselessTests, Is.True);
            Assert.That(loaded.since, Is.EqualTo("origin/main"));
            Assert.That(loaded.changes.files.Single().relativePath, Is.EqualTo("A.cs"));
            Assert.That(loaded.changes.files.Single().lines.Select(range => range.start + "-" + range.end), Is.EqualTo(new[] { "1-2", "7-7" }));
            Assert.That(loaded.changes.outsideTargets, Is.EqualTo(new[] { "B/C.cs" }));
            Assert.That(loaded.changes.outsideFolders.Single().path + ": " + loaded.changes.outsideFolders.Single().files, Is.EqualTo("B: 1"));
            Assert.That(loaded.onlyMissed, Is.EqualTo("/p/reports/1"));
            Assert.That(loaded.missed.earlier, Is.EqualTo(3));
            Assert.That(loaded.missed.cannotRun, Is.EqualTo(1));
            Assert.That(loaded.missed.notFound.Single().originalText, Is.EqualTo("a + b"));
            Assert.That(loaded.exclude, Is.EqualTo("/Generated/"));
            Assert.That(loaded.excludeCode, Is.EqualTo("^Log"));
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
            Assert.That(new[] { result.outcome, result.lastStartedTest, result.guardKind, result.detail }, Is.EqualTo(new[] { "Killed", "T.A", "Loop", "d\r\ne\n" }));
            Assert.That(result.failedTests, Is.EqualTo(new[] { "T.A" }));
            Assert.That(result.failedByCheck, Is.EqualTo(new[] { "T.A" }));
            Assert.That(new[] { result.id, result.total, result.passed, result.stoppedBySetUp }, Is.EqualTo(new[] { 7, 14, 13, 2 }));
            Assert.That(result.durationMs, Is.EqualTo(1234L));
            Assert.That(loaded.recorded, Is.EqualTo(1));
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
            Assert.That(SessionStore.LoadOrNull(paths), Is.Null);
        }

        /// <summary>
        /// A state written by another version of UniMutation cannot be continued safely, so it is rejected instead of
        /// being read with missing or misread values.
        /// </summary>
        [Test]
        public void LoadOrNull_OtherSchemaVersion_Throws()
        {
            SessionState state = FullState();
            state.schemaVersion = SessionState.CurrentSchemaVersion - 1;
            SessionStore.Save(paths, state);

            Assert.Throws<InvalidDataException>(() => SessionStore.LoadOrNull(paths));
        }

        /// <summary>
        /// Saving again replaces the earlier state and leaves no temporary file behind.
        /// </summary>
        [Test]
        public void Save_Twice_ReplacesTheState()
        {
            SessionState state = FullState();
            SessionStore.Save(paths, state);
            state.nextIndex = 2;

            SessionStore.Save(paths, state);

            Assert.That(SessionStore.LoadOrNull(paths).nextIndex, Is.EqualTo(2));
            Assert.That(
                Directory.GetFiles(paths.SessionDirectory), Is.EquivalentTo(new[] { paths.StatePath, paths.ResultsPath, paths.PrepareResponsePath }));
        }

        /// <summary>
        /// The launcher, which shares no code with the Editor, finds how many results there are and where the reports go by these names.
        /// </summary>
        [Test]
        public void Save_WritesTheFieldsThatTheLauncherReads()
        {
            SessionStore.Save(paths, FullState());

            string[] lines = File.ReadAllLines(paths.StatePath);

            Assert.That(lines.Length, Is.EqualTo(1));
            Assert.That(lines[0], Does.Contain("\"recorded\":1,"));
            Assert.That(lines[0], Does.Contain("\"outputDirectory\":\"/reports/run\""));
        }

        /// <summary>
        /// The state is written before and after every mutant, so what is written then must not grow with the mutants and their results,
        /// or hold the changes, which can be as many.
        /// </summary>
        [Test]
        public void Save_WithManyMutantsAndResults_WritesASmallState()
        {
            SessionState state = FullState();
            SessionStore.Save(paths, state);
            long before = new FileInfo(paths.StatePath).Length;
            state.catalog.AddRange(Enumerable.Range(100, 100).Select(id => new MutantRecordData { id = id }));
            state.results.AddRange(Enumerable.Range(100, 100).Select(id => new MutantResultData { id = id }));

            SessionStore.Save(paths, state);

            Assert.That(new FileInfo(paths.StatePath).Length, Is.LessThan(before + 10));
            Assert.That(File.ReadAllText(paths.StatePath), Does.Not.Contain("\"changes\""));
        }

        /// <summary>
        /// Each save adds the results since the last one behind the others, also in another Editor.
        /// </summary>
        [Test]
        public void Save_NewResults_AreAddedToTheEarlierOnes()
        {
            SessionStore.Save(paths, StateWithResults(1, 2));

            SessionState next = SessionStore.LoadOrNull(paths);
            next.results.Add(new MutantResultData { id = 3 });
            SessionStore.Save(paths, next);
            next.results.Add(new MutantResultData { id = 2 });
            SessionStore.Save(paths, next);

            Assert.That(File.ReadAllLines(paths.ResultsPath).Length, Is.EqualTo(4));
            Assert.That(SessionStore.LoadOrNull(paths).results.Select(result => result.id), Is.EqualTo(new[] { 1, 2, 3, 2 }));
        }

        /// <summary>
        /// A save that fails at the results leaves the previous state, because a state that counts results which are not there cannot be
        /// continued.
        /// </summary>
        [Test]
        public void Save_ResultsCannotBeWritten_KeepsThePreviousState()
        {
            SessionState state = new SessionState { nextIndex = 1 };
            SessionStore.Save(paths, state);
            Directory.CreateDirectory(paths.ResultsPath);
            state.nextIndex = 2;
            state.results.Add(new MutantResultData { id = 1 });

            Assert.Catch(() => SessionStore.Save(paths, state));

            Assert.That(SessionStore.LoadOrNull(paths).nextIndex, Is.EqualTo(1));
        }

        /// <summary>
        /// An Editor that is killed between the two files of a save leaves results that its state does not know of, and the last one can be
        /// cut off. Its mutant is recorded as the one that was running, so the results are dropped, or it would have two.
        /// </summary>
        [TestCase("{\"id\":3}\n")]
        [TestCase("{\"id\":3}\n{\"id\":4,\"outc")]
        [TestCase("{\"id\":3,\"outc")]
        public void LoadOrNull_ResultsThatTheStateDoesNotCount_AreDropped(string rest)
        {
            SessionStore.Save(paths, StateWithResults(1, 2));
            File.AppendAllText(paths.ResultsPath, rest);

            SessionState next = SessionStore.LoadOrNull(paths);
            int[] loaded = next.results.Select(result => result.id).ToArray();
            next.results.Add(new MutantResultData { id = 5 });
            SessionStore.Save(paths, next);

            Assert.That(loaded, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(SessionStore.LoadOrNull(paths).results.Select(result => result.id), Is.EqualTo(new[] { 1, 2, 5 }));
        }

        /// <summary>
        /// A state that counts more results than there are was not written by a run, and going on would report mutants as not run.
        /// </summary>
        [Test]
        public void LoadOrNull_FewerResultsThanTheStateCounts_Throws()
        {
            SessionStore.Save(paths, StateWithResults(1, 2));
            File.WriteAllLines(paths.ResultsPath, File.ReadAllLines(paths.ResultsPath).Take(1));

            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => SessionStore.LoadOrNull(paths));

            Assert.That(exception.Message, Does.Contain("1 of 2"));
        }

        private static SessionState StateWithResults(params int[] ids)
        {
            return new SessionState { results = ids.Select(id => new MutantResultData { id = id }).ToList() };
        }

        // The worker writes it before the first save, and the list of mutants is read from there.
        private void WriteResponse()
        {
            SessionState state = FullState();
            PrepareResponseData response = new PrepareResponseData { mutants = state.catalog.ToArray(), changes = state.changes };
            File.WriteAllText(paths.PrepareResponsePath, JsonUtility.ToJson(response));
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
                changes = new ChangesData
                {
                    files = new[]
                    {
                        new ChangedFileData
                        {
                            relativePath = "A.cs",
                            lines = new[] { new LineRangeData { start = 1, end = 2 }, new LineRangeData { start = 7, end = 7 } },
                        },
                    },
                    outsideTargets = new[] { "B/C.cs" },
                    outsideFolders = new[] { new FolderData { path = "B", files = 1 } },
                },
                onlyMissed = "/p/reports/1",
                missed = new MissedData { earlier = 3, cannotRun = 1, notFound = new[] { new MutantRecordData { originalText = "a + b" } } },
                exclude = "/Generated/",
                excludeCode = "^Log",
                switches = new[] { new SwitchData { assemblyName = "Core", typeName = "UniMutation.Generated.MutantSwitch" } },
                plan = new List<int> { 2, 5, 9 },
                nextIndex = 1,
                currentId = 5,
                currentCancelReason = SessionState.CancelRunDeadline,
                attempt = 4,
                baselineTotal = 14,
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
                        durationMs = 1234, guardKind = "Loop", detail = "d\r\ne\n",
                    },
                },
                failureReason = "reason",
            };
        }
    }
}
