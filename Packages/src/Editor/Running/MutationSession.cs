using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UniMutation.Editor.Finishing;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;
using UniMutation.Editor.Worker;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using Debug = UnityEngine.Debug;
using SessionState = UniMutation.Editor.Session.SessionState;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Runs the planned mutants one after another in this Editor: first all the tests against the original code, then,
    /// against each mutant, the tests that run its code. The state is saved after every step so that a relaunched Editor
    /// continues where this one stopped, and the Editor exits when every mutant is done or the session cannot go on.
    /// </summary>
    internal sealed class MutationSession
    {
        private const string LogPrefix = "[UniMutation] ";
        private const string TestRunnerAssembly = "UnityEditor.TestRunner";
        private const int FailedTestsInMessage = 10;

        private readonly SessionState state;
        private readonly SessionPaths paths;
        private readonly SwitchAccess switchAccess;
        private readonly TestJobs testJobs;
        private readonly FinishedTestRuns finishedRuns = FinishedTestRuns.ResolveOrNull();
        private readonly TickHandlers tickHandlers = TickHandlers.ResolveOrNull();
        private readonly LogGuard logGuard;
        private readonly GuardDeadline guardDeadline;
        private readonly Heartbeat heartbeat;
        private readonly TestRunnerApi api;
        private readonly int reachSize;
        private readonly RunFailures failures;
        private ReachRecorder recorder;
        private string[] baselineNames = Array.Empty<string>();
        private bool fixturesAreShared;
        private TestReach reach;
        private UselessTestSearch search;
        private TestSelection selection;
        private bool running;
        private bool exiting;
        private string runGuid = "";
        private Stopwatch runClock = new Stopwatch();
        private RunDeadline runDeadline;
        private double runLimitSeconds = double.PositiveInfinity;
        private bool[] reachedByTests;
        // How many mutants this Editor has started.
        private int startedMutants;

        // The result of the mutant that has just run, until a test that failed with it has passed without it.
        private MutantResultData unconfirmed;
        private bool isConfirming;

        private MutationSession(
            SessionState state, SessionPaths paths, SwitchAccess switchAccess, TestJobs testJobs, LogGuard logGuard, TestRunnerApi api)
        {
            this.state = state;
            this.paths = paths;
            this.switchAccess = switchAccess;
            this.testJobs = testJobs;
            this.logGuard = logGuard;
            this.api = api;
            guardDeadline = new GuardDeadline(state.guardSeconds * Stopwatch.Frequency);
            heartbeat = new Heartbeat(paths.HeartbeatPath);
            failures = new RunFailures(FailureSource.FromLoaded(state.targetAssemblies, state.testAssemblies));
            reachSize = state.catalog.Select(mutant => mutant.id).DefaultIfEmpty(-1).Max() + 1;
        }

        /// <summary>
        /// Records how the previous Editor left the mutant it was running, then runs the remaining mutants from the
        /// Editor's update loop. Returns right away; the Editor exits when the session ends.
        /// </summary>
        /// <exception cref="FatalSessionException">The previous Editor froze, crashed or ran out of memory while the original code was tested.</exception>
        /// <exception cref="InvalidOperationException">The mutated code or a test framework part is missing.</exception>
        public static void Start(SessionState state, SessionPaths paths)
        {
            state.attempt += 1;
            RecordPreviousExit(state, ReadOrEmpty(paths.LastExitPath), ReadOrEmpty(paths.CurrentTestPath));
            DeleteIfExists(paths.LastExitPath);
            DeleteIfExists(paths.CurrentTestPath);
            state.phase = SessionState.Running;
            SessionStore.Save(paths.StatePath, state);
            Debug.Log(LogPrefix + "attempt " + state.attempt + ": " + state.nextIndex + " of " + state.plan.Count + " mutants done");

            SwitchAccess switchAccess = SwitchAccess.Resolve(state.switches);
            TestJobs testJobs = TestJobs.Resolve();
            LogGuard logGuard = LogGuard.Install(state.logLimit, switchAccess);
            TestRunnerApi api = ScriptableObject.CreateInstance<TestRunnerApi>();
            // Nothing else references the object, and Unity unloads unreferenced objects when assets are unloaded.
            api.hideFlags = HideFlags.HideAndDontSave;
            MutationSession session = new MutationSession(state, paths, switchAccess, testJobs, logGuard, api);
            api.RegisterCallbacks(new Callbacks(session));
            EditorApplication.update = UpdateHandlers.Arrange(EditorApplication.update, session.Tick, TestRunnerAssembly, null, null);
        }

        // Whether an earlier launch of this search has run all the tests without mutants.
        private bool ContinuesSearch => state.findUselessTests && state.baselineTotal >= 0;

        /// <summary>
        /// Records the mutant the previous Editor was running from how that Editor ended, or leaves it to run again, and
        /// leaves nothing running.
        /// </summary>
        /// <param name="lastExitText">The watchdog's exit record, or "" when there is none.</param>
        /// <param name="lastStartedTest">The test that had started last, or "".</param>
        /// <exception cref="FatalSessionException">The previous Editor froze, crashed or ran out of memory while the original code was tested.</exception>
        internal static void RecordPreviousExit(SessionState state, string lastExitText, string lastStartedTest)
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(
                state.currentId, state.currentCancelReason, lastExitText, state.currentFollowsMutant);
            if (decision.Kind == PreviousExitKind.Fatal)
            {
                throw new FatalSessionException(
                    decision.Detail + (lastStartedTest == "" ? "" : "; the last test that started: " + lastStartedTest));
            }

            if (decision.Kind == PreviousExitKind.RunAgain)
            {
                // The mutant stays at nextIndex, so it is the next one this Editor starts.
                RequireCurrentIsNext(state);
                Debug.Log(LogPrefix + "mutant " + state.currentId + " ran out of memory after other mutants; running it again ("
                    + decision.Detail + ")");
            }

            if (decision.Kind == PreviousExitKind.Record)
            {
                RequireCurrentIsNext(state);
                MutantResults.Add(state.results, new MutantResultData
                {
                    id = state.currentId,
                    outcome = decision.Outcome,
                    lastStartedTest = lastStartedTest,
                    detail = decision.Detail,
                });
                Debug.Log(LogPrefix + "mutant " + state.currentId + " -> " + decision.Outcome + " (" + decision.Detail + ")");
                state.nextIndex += 1;
            }

            state.currentId = SessionState.NothingRunning;
            state.currentCancelReason = "";
            state.currentFollowsMutant = false;
        }

        // The running mutant is always the next one in the plan; anything else means the saved state is broken, and
        // recording it would put the result on the wrong mutant.
        private static void RequireCurrentIsNext(SessionState state)
        {
            if (state.nextIndex >= state.plan.Count || state.plan[state.nextIndex] != state.currentId)
            {
                throw new InvalidDataException(
                    "The running mutant " + state.currentId + " is not the next one in the plan (position " + state.nextIndex + ").");
            }
        }

        private void Tick()
        {
            Guarded(TickBody);
        }

        private void TickBody()
        {
            heartbeat.WriteThrottled();
            // Still to do when a handler has thrown, because Unity then skips the ones behind it.
            BringReachedByTestsBack();
            if (running)
            {
                CheckRunningLimits();
                return;
            }

            if (!testJobs.IsIdle())
            {
                return;
            }

            finishedRuns?.Release();
            // Every launch records again which tests reach a mutant instead of saving it, as each one runs the baseline anyway.
            if (reach == null)
            {
                StartBaseline();
                return;
            }

            if (unconfirmed != null)
            {
                StartConfirmation();
                return;
            }

            if (search != null)
            {
                StartNextOfSearch();
                return;
            }

            StartNextMutant();
        }

        private void StartBaseline()
        {
            if (!ContinuesSearch)
            {
                StartRun(SessionState.Baseline, Array.Empty<string>());
                return;
            }

            // The tests that are done never run again. The others have to run first in every launch, so that static state that
            // they set up once does not come from a mutant.
            baselineNames = UselessTestSearch.TestsLeft(state.tests, state.results);
            if (baselineNames.Length == 0)
            {
                Finish();
                return;
            }

            fixturesAreShared = AreFixturesShared();
            StartRun(SessionState.Baseline, baselineNames);
        }

        private void StartNextOfSearch()
        {
            SearchStep step = search.NextOrNull(state.plan, state.nextIndex);
            if (step == null)
            {
                Finish();
                return;
            }

            // The mutant that runs is always the one at nextIndex, so the chosen one changes places with it.
            int id = state.plan[step.Position];
            state.plan[step.Position] = state.plan[state.nextIndex];
            state.plan[state.nextIndex] = id;
            selection = step.Selection;
            StartRun(id, selection.Names);
        }

        private void StartNextMutant()
        {
            while (state.nextIndex < state.plan.Count)
            {
                int id = state.plan[state.nextIndex];
                selection = reach.SelectFor(id);
                if (selection.Count > 0)
                {
                    StartRun(id, selection.Names);
                    return;
                }

                // Saved with the next mutant that runs; an Editor that stops before then comes to the same result again.
                state.results.Add(new MutantResultData { id = id, outcome = RunnerOutcome.NoCoverage, total = 0, passed = 0 });
                state.nextIndex += 1;
            }

            Finish();
        }

        private void CheckRunningLimits()
        {
            bool overLog = logGuard.Tripped;
            bool overTime = runClock.Elapsed.TotalSeconds > runLimitSeconds;
            if (overLog && MeasuresTimes)
            {
                // Every mutant would hit the same limit, so the session has nothing to compare them with.
                throw new FatalSessionException("baseline exceeded the log limit");
            }

            if ((overLog || overTime) && isConfirming)
            {
                FinishConfirmation(false);
                return;
            }

            if (overLog)
            {
                Cancel(SessionState.CancelLogFlood);
                return;
            }

            if (overTime)
            {
                Cancel(SessionState.CancelRunDeadline);
            }
        }

        // No names runs all the tests.
        private void StartRun(int id, string[] testNames)
        {
            failures.Clear();
            state.currentId = id;
            state.currentCancelReason = "";
            state.currentFollowsMutant = id != SessionState.Baseline && startedMutants > 0;
            if (id != SessionState.Baseline)
            {
                startedMutants += 1;
            }

            // Saved before the tests start, so an Editor that freezes on this mutant leaves its id on disk.
            SessionStore.Save(paths.StatePath, state);
            Debug.Log(LogPrefix + (id == SessionState.Baseline ? "baseline" : "mutant " + id) + " started");
            Execute(id, testNames);
        }

        private void Execute(int activeId, string[] testNames)
        {
            switchAccess.SetActiveId(activeId);
            switchAccess.SetGuardsEnabled(true);
            switchAccess.ResetGuard();
            logGuard.ResetForRun();
            RestartGuardDeadline();
            File.WriteAllText(paths.CurrentTestPath, "");
            running = true;
            // Without mutants there is nothing to compare with yet. A test that never ends there is stopped by the framework's
            // own timeout, and a frozen Editor by the watchdog.
            runLimitSeconds = MeasuresTimes ? double.PositiveInfinity : runDeadline.SecondsFor(testNames);
            runClock = Stopwatch.StartNew();
            runGuid = api.Execute(new ExecutionSettings(FilterFor(testNames)));
            // The framework has just added its handler behind those of the project.
            ArrangeHandlers();
        }

        // Whether this run records what each test reaches apart from what the handlers of the project reach.
        private bool SetsHandlersApart => reach == null && state.findUselessTests;

        // Puts the session's handlers of the update and the tick in place. Unity raises the tick apart from the update, also
        // while a test runs, so its handlers are set apart in the same way.
        private void ArrangeHandlers()
        {
            EditorApplication.CallbackFunction before = SetsHandlersApart ? PutReachedByTestsAside : (EditorApplication.CallbackFunction)null;
            EditorApplication.CallbackFunction after = SetsHandlersApart ? BringReachedByTestsBack : (EditorApplication.CallbackFunction)null;
            EditorApplication.update = UpdateHandlers.Arrange(EditorApplication.update, Tick, TestRunnerAssembly, before, after);
            tickHandlers?.Enclose(this, before, after);
        }

        // A project can add its handlers again while the tests run, which puts them behind the session's, and every test after
        // that would reach what they run. So the handlers are put in place again whenever a test or a suite starts or finishes.
        private void ArrangeHandlersAgain()
        {
            if (recorder != null && SetsHandlersApart)
            {
                ArrangeHandlers();
            }
        }

        // A mutant can leave static state behind that fails tests from then on, also without it. Every mutant after it would
        // look detected, so a search runs a test that failed, and one that a setup stopped, once more without the mutant.
        private void StartConfirmation()
        {
            string[] names = search.FastestOf(failures.Failed).Concat(search.FastestOf(failures.Stopped)).ToArray();
            if (names.Length == 0)
            {
                // No names would run all the tests.
                FinishConfirmation(true);
                return;
            }

            isConfirming = true;
            Execute(SessionState.Baseline, names);
        }

        private void FinishConfirmation(bool passed)
        {
            MutantResultData result = unconfirmed;
            unconfirmed = null;
            isConfirming = false;
            if (passed)
            {
                RecordAndAdvance(result);
                return;
            }

            // Nothing tells whether this mutant left the state behind or an earlier one that failed no test, so its failures do
            // not count either.
            result.outcome = RunnerOutcome.RuntimeError;
            result.failedTests = Array.Empty<string>();
            result.failedByCheck = Array.Empty<string>();
            result.stoppedBySetUp = 0;
            result.guardKind = "";
            result.detail = "tests that failed with it also fail without it afterwards";
            RecordAndAdvance(result);
            GoOnInNewEditor("tests keep failing without a mutant");
        }

        private void GoOnInNewEditor(string reason)
        {
            BeginExit();
            Debug.Log(LogPrefix + reason + "; going on in a new Editor");
            EditorApplication.Exit(RunnerExitCodes.Relaunch);
        }

        // The framework stops without a result when something throws or logs an error in one of its steps before the tests, such
        // as an IPrebuildSetup.
        private void OnRunFailed(string message)
        {
            // It can also stop in a step after the tests, when their results have been taken in.
            if (!running)
            {
                return;
            }

            if (isConfirming)
            {
                FinishConfirmation(false);
                return;
            }

            string detail = "the test framework stopped before it had the results of the tests: " + message;
            if (state.currentId == SessionState.Baseline)
            {
                throw new FatalSessionException("baseline failed: " + detail);
            }

            if (!state.currentFollowsMutant)
            {
                RecordAndAdvance(EndMutant(RunnerOutcome.RuntimeError, -1, -1, "", detail));
                return;
            }

            // Something that an earlier mutant left behind, such as a task that throws later, stops the framework too. The
            // mutant stays the next one in the plan, and the new Editor runs it first.
            Debug.Log(LogPrefix + "mutant " + state.currentId + " has no result after other mutants; running it again (" + detail + ")");
            state.currentId = SessionState.NothingRunning;
            SessionStore.Save(paths.StatePath, state);
            GoOnInNewEditor("the test framework stopped");
        }

        // The handlers of the project, those of the update and those of the tick, run between these two. What they reach belongs
        // to no test: a mutant there fails whatever test is running at that moment, and a search would take that test for a useful
        // one.
        private void PutReachedByTestsAside()
        {
            // Without a recorder the tests have not started or are over, and nothing is marked.
            if (recorder != null)
            {
                reachedByTests = TakeReached();
            }
        }

        private void BringReachedByTestsBack()
        {
            if (reachedByTests != null)
            {
                switchAccess.ExchangeReached(reachedByTests);
                reachedByTests = null;
            }
        }

        private Filter FilterFor(string[] testNames)
        {
            // Once the tests are known, their names replace the filter of the user. The framework matches a regular expression with
            // every test of the project several times per run, which takes far longer than the tests themselves when there are many.
            if (testNames.Length == 0 && reach != null && state.testFilters.Length > 0)
            {
                testNames = state.tests.Select(test => test.fullName).Distinct().ToArray();
            }

            if (testNames.Length == 0)
            {
                return new Filter { testMode = TestMode.EditMode, assemblyNames = state.testAssemblies, groupNames = state.testFilters };
            }

            // The names come from the baseline, so the assemblies add nothing to them unless another assembly has a test of
            // the same name. The framework asks every test of the project for the name of its assembly, and in Unity 2022.3
            // each answer leaks, which adds up over the mutants of a run.
            return new Filter
            {
                testMode = TestMode.EditMode,
                assemblyNames = fixturesAreShared ? state.testAssemblies : Array.Empty<string>(),
                testNames = testNames,
            };
        }

        // The recording starts here, after the framework has listed the tests. It does that once per launch, so the code
        // that only the sources of test cases run is in the same place as the code that only runs while the Editor loads:
        // it is over before a mutant is switched on, and no test can detect one there.
        private void OnRunStarted()
        {
            if (running)
            {
                RestartGuardDeadline();
            }

            if (running && state.currentId == SessionState.Baseline)
            {
                // In a search, a setup that every test shares would make each of them meet its mutants, which takes as long as all
                // the tests every time and tells nothing about a single one.
                recorder = new ReachRecorder(reachSize, !state.findUselessTests);
                TakeReached();
            }
        }

        // Returns the mutants reached since the last call, and starts over.
        private bool[] TakeReached()
        {
            return switchAccess.ExchangeReached(new bool[reachSize]);
        }

        private void OnTestStarted(ITestAdaptor test)
        {
            if (!running)
            {
                return;
            }

            ArrangeHandlersAgain();
            if (test.IsSuite)
            {
                recorder?.SuiteStarted(TakeReached());
                SetGuardDeadline(guardDeadline.SuiteChanged(Stopwatch.GetTimestamp()));
                return;
            }

            recorder?.TestStarted(TakeReached());
            logGuard.ResetForTest();
            // The deadline is per test: a test the guard stopped must not make the following tests trip it too.
            SetGuardDeadline(guardDeadline.TestStarted(test.FullName, Stopwatch.GetTimestamp()));
            // An Editor that freezes while it confirms leaves no name, because that test did not run against the mutant.
            if (!isConfirming)
            {
                File.WriteAllText(paths.CurrentTestPath, test.FullName);
            }
        }

        private void OnTestFinished(ITestResultAdaptor result)
        {
            if (running)
            {
                long now = Stopwatch.GetTimestamp();
                SetGuardDeadline(result.Test.IsSuite ? guardDeadline.SuiteChanged(now) : guardDeadline.TestFinished(now));
            }

            if (running && !isConfirming && !result.Test.IsSuite && result.TestStatus == TestStatus.Failed)
            {
                failures.Add(result.FullName, result.ResultState, result.Message, result.StackTrace);
            }

            if (recorder == null)
            {
                return;
            }

            ArrangeHandlersAgain();
            if (!result.Test.IsSuite)
            {
                recorder.TestFinished(result.FullName, TakeReached());
                return;
            }

            List<ITestResultAdaptor> tests = new List<ITestResultAdaptor>();
            CollectTests(result, tests);
            recorder.SuiteFinished(tests.Select(test => test.FullName), IsAboveFixtures(result.Test, tests), TakeReached());
        }

        private void OnRunFinished(ITestResultAdaptor result)
        {
            // A cancelled run may still report; its mutant is already recorded.
            if (!running)
            {
                return;
            }

            List<ITestResultAdaptor> tests = new List<ITestResultAdaptor>();
            CollectTests(result, tests);
            List<ITestResultAdaptor> failed = tests.Where(test => test.TestStatus == TestStatus.Failed).ToList();
            if (state.currentId == SessionState.Baseline)
            {
                FinishBaseline(tests, failed.Select(test => test.FullName).ToArray());
                return;
            }

            if (isConfirming)
            {
                FinishConfirmation(tests.Count > 0 && failed.Count == 0 && !switchAccess.GuardFired && !logGuard.Tripped);
                return;
            }

            // The results are complete, while the framework can report one test several times as the tests run.
            failures.Clear();
            failed.ForEach(test => failures.Add(test.FullName, test.ResultState, test.Message, test.StackTrace));
            int passed = tests.Count(test => test.TestStatus == TestStatus.Passed);
            OutcomeClassification classification = OutcomeClassifier.Classify(
                logGuard.Tripped, switchAccess.GuardFired, switchAccess.GuardFiredKind, tests.Count, selection.Count, failures.Count);
            string detail = classification.Outcome == RunnerOutcome.LogFlood ? LogFloodDetail() : classification.Detail;
            MutantResultData ended = EndMutant(classification.Outcome, tests.Count, passed, classification.GuardKind, detail);
            if (search == null || failures.Count == 0)
            {
                RecordAndAdvance(ended);
                return;
            }

            // The confirmation starts on a later update, once the test framework has cleaned this run up.
            unconfirmed = ended;
            running = false;
        }

        // The suite of a fixture has the type of its tests, and the one of a test method with several cases has the method. A
        // [SetUpFixture] has another type, and a namespace or an assembly has none.
        private static bool IsAboveFixtures(ITestAdaptor suite, List<ITestResultAdaptor> tests)
        {
            return suite.Method == null && tests.All(test => test.Test.TypeInfo?.FullName != suite.TypeInfo?.FullName);
        }

        private void FinishBaseline(List<ITestResultAdaptor> tests, string[] failed)
        {
            // A search that goes on has shown that the project can be tested, and runs only the tests that are left.
            if (!ContinuesSearch)
            {
                RequireTestable(tests, failed);
            }

            if (logGuard.Tripped)
            {
                throw new FatalSessionException("baseline exceeded the log limit");
            }

            if (switchAccess.GuardFired)
            {
                throw new FatalSessionException("guard fired during baseline");
            }

            if (state.baselineTotal < 0)
            {
                state.baselineTotal = tests.Count;
                state.tests = tests.Select(test => new TestRecordData
                {
                    fullName = test.FullName,
                    fixture = test.Test.TypeInfo?.FullName ?? "(unknown)",
                }).ToList();
            }

            HashSet<string> failedNames = new HashSet<string>(failed);
            foreach (TestRecordData test in state.tests.Where(test => failedNames.Contains(test.fullName)))
            {
                test.failedWithoutMutants = true;
            }

            Debug.Log(LogPrefix + "baseline passed " + (tests.Count - failed.Length) + " tests");
            if (failed.Length > 0)
            {
                Debug.Log(LogPrefix + "left out because they fail without mutants: " + string.Join(", ", failed));
            }

            reach = recorder.Finish(
                tests.Select(test => test.FullName), failedNames, baselineNames.Length == 0, switchAccess.ExchangeReached(null));
            recorder = null;
            CountReachedByTests();
            fixturesAreShared = AreFixturesShared();
            Dictionary<string, double> seconds = BaselineSeconds.Measure(
                tests.Select(test => (test.FullName, test.Duration)).ToList(), runClock.Elapsed.TotalSeconds);
            runDeadline = new RunDeadline(seconds, state.runSeconds);
            search = state.findUselessTests ? ContinueSearch(seconds) : null;
            state.currentId = SessionState.NothingRunning;
            SessionStore.Save(paths.StatePath, state);
            running = false;
        }

        private void RequireTestable(List<ITestResultAdaptor> tests, string[] failed)
        {
            if (tests.Count == 0)
            {
                string matching = state.testFilters.Length == 0 ? "" : " that match " + string.Join(";", state.testFilters);
                // An asmdef for more platforms than the Editor holds PlayMode tests, which a run does not start. That is the
                // usual cause, but an Editor-only assembly can also have no tests, so the hint is put as a condition.
                throw new FatalSessionException("baseline failed: no EditMode tests ran in " + string.Join(", ", state.testAssemblies)
                    + matching + " (if a test asmdef is for more platforms than the Editor, its tests are PlayMode tests)");
            }

            // A few failing tests can be left out, and some fail only because their target is mutated. When most of them fail,
            // the cause is the project or its setup, and the mutants would say nothing.
            if (failed.Length * 2 > tests.Count)
            {
                throw new FatalSessionException("baseline failed: " + failed.Length + " of " + tests.Count + " tests failed: "
                    + string.Join(", ", failed.Take(FailedTestsInMessage)));
            }

            // Every launch runs the baseline again on the freshly compiled code; a different count means the tests
            // changed under the session, and the outcomes recorded so far no longer compare.
            if (state.baselineTotal >= 0 && tests.Count != state.baselineTotal)
            {
                throw new FatalSessionException("baseline test count changed from " + state.baselineTotal + " to " + tests.Count);
            }
        }

        private bool AreFixturesShared()
        {
            return FixtureNames.AreShared(
                state.tests.Select(test => test.fixture), state.testAssemblies, AppDomain.CurrentDomain.GetAssemblies());
        }

        // Starts the search, with what the earlier launches found out.
        private UselessTestSearch ContinueSearch(Dictionary<string, double> seconds)
        {
            UselessTestSearch continued = new UselessTestSearch(reach, seconds, state.catalog);
            foreach (MutantResultData result in state.results)
            {
                IReadOnlyCollection<string> detecting = DetectingTests.ByCheck(result);
                continued.Clear(detecting);
                if (RunnerOutcome.IsComplete(result.outcome))
                {
                    continued.Learn(result.id, result.total, detecting.Count);
                }
                else
                {
                    continued.LearnStopped(result.id);
                }
            }

            foreach (MetTestsData met in state.met)
            {
                continued.SkipMet(met.mutantId, met.tests.Select(position => state.tests[position].fullName));
            }

            continued.Limit(state.tests);
            return continued;
        }

        private void Cancel(string reason)
        {
            if (state.currentCancelReason != reason)
            {
                // Saved before cancelling: if the Editor freezes while stopping the run and the watchdog kills it, the
                // next Editor records this reason instead of the kill.
                state.currentCancelReason = reason;
                SessionStore.Save(paths.StatePath, state);
            }

            if (TestRunnerApi.CancelTestRun(runGuid))
            {
                bool flood = reason == SessionState.CancelLogFlood;
                RecordAndAdvance(EndMutant(
                    flood ? RunnerOutcome.LogFlood : RunnerOutcome.TimeoutRunDeadline,
                    -1,
                    -1,
                    "",
                    flood ? LogFloodDetail() : "tests ran longer than " + Math.Ceiling(runLimitSeconds) + " s"));
                return;
            }

            // False means the run has not started yet or is already being cancelled; the next update tries again.
            if (runClock.Elapsed.TotalSeconds > runLimitSeconds + state.runSeconds)
            {
                throw new FatalSessionException("CancelTestRun kept returning false for mutant " + state.currentId);
            }
        }

        // Ends the mutant that is running and returns how it went.
        private MutantResultData EndMutant(string outcome, int total, int passed, string guardKind, string detail)
        {
            switchAccess.SetActiveId(SessionState.Baseline);
            return new MutantResultData
            {
                id = state.currentId,
                outcome = outcome,
                failedTests = failures.Failed,
                failedByCheck = failures.FailedByCheck,
                stoppedBySetUp = failures.Stopped.Length,
                lastStartedTest = ReadOrEmpty(paths.CurrentTestPath),
                total = total,
                passed = passed,
                durationMs = (long)runClock.Elapsed.TotalMilliseconds,
                guardKind = guardKind,
                detail = detail,
            };
        }

        private void RecordAndAdvance(MutantResultData result)
        {
            RequireCurrentIsNext(state);
            MutantResults.Add(state.results, result);
            TakeInTests(result.id, result.outcome, DetectingTests.ByCheck(result));
            Debug.Log(LogPrefix + "mutant " + state.currentId + " -> " + result.outcome);
            state.currentId = SessionState.NothingRunning;
            state.currentCancelReason = "";
            state.nextIndex += 1;
            SessionStore.Save(paths.StatePath, state);
            // The next mutant starts on a later update, once the test framework has cleaned this run up.
            running = false;
        }

        private void TakeInTests(int id, string outcome, IReadOnlyCollection<string> detecting)
        {
            if (!RunnerOutcome.IsComplete(outcome))
            {
                // Some of the tests did not get to run. The mutant would stop the next ones too, so it does not come back.
                search?.Clear(detecting);
                search?.LearnStopped(id);
                return;
            }

            HashSet<string> ran = new HashSet<string>(reach.NamesOf(selection));
            List<int> positions = Enumerable.Range(0, state.tests.Count).Where(position => ran.Contains(state.tests[position].fullName)).ToList();
            // A test that a setup stopped would be stopped again, so it has met the mutant, but it has not been tried.
            HashSet<string> stopped = new HashSet<string>(failures.Stopped);
            foreach (TestRecordData test in positions.Select(position => state.tests[position]).Where(test => !stopped.Contains(test.fullName)))
            {
                test.tried += 1;
            }

            if (search == null)
            {
                return;
            }

            search.Record(id, ran, detecting);
            search.Limit(state.tests);
            MetTestsData met = state.met.Find(other => other.mutantId == id) ?? new MetTestsData { mutantId = id };
            state.met.Remove(met);
            if (search.HasWaiting(id))
            {
                met.tests = met.tests.Concat(positions).ToArray();
                state.met.Add(met);
                state.plan.Add(id);
            }
        }

        private void Finish()
        {
            BeginExit();
            Debug.Log(LogPrefix + state.nextIndex + " of " + state.plan.Count + " mutants done; writing the reports");
            try
            {
                FinishPhase.Run(state, paths, WorkerClient.FromCommandFile(paths.WorkerCommandPath), heartbeat);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                FatalHandler.RestoreAndExit(paths, exception.Message);
                return;
            }

            Debug.Log(LogPrefix + "reports written to " + state.outputDirectory);
            EditorApplication.Exit(RunnerExitCodes.Success);
        }

        private void CountReachedByTests()
        {
            HashSet<int> planned = new HashSet<int>(state.plan);
            HashSet<string> ran = new HashSet<string>(baselineNames);
            foreach (TestRecordData test in state.tests.Where(test => ran.Count == 0 || ran.Contains(test.fullName)))
            {
                test.reached = reach.MutantsOf(test.fullName).Count(planned.Contains);
            }
        }

        // The test framework catches exceptions from its callbacks and only logs them, so every entry from the Editor
        // catches its own; otherwise a runner error would surface much later as a mutant that never finished.
        private void Guarded(Action action)
        {
            if (exiting)
            {
                return;
            }

            try
            {
                action();
            }
            catch (Exception exception)
            {
                BeginExit();
                Debug.LogException(exception);
                FatalHandler.RestoreAndExit(paths, exception.Message);
            }
        }

        // Exiting can return before the process ends, so the flag keeps later updates and callbacks from acting.
        private void BeginExit()
        {
            exiting = true;
            EditorApplication.update -= Tick;
            logGuard.Uninstall();
        }

        // A confirmation runs a few tests again after a mutant, which can have made them slower.
        private bool MeasuresTimes => state.currentId == SessionState.Baseline && !isConfirming;

        private void RestartGuardDeadline()
        {
            SetGuardDeadline(guardDeadline.RunStarted(Stopwatch.GetTimestamp(), MeasuresTimes));
        }

        // After a log flood it stays in the past, so a later test that floods is stopped as well.
        private void SetGuardDeadline(long deadline)
        {
            switchAccess.SetDeadline(logGuard.Tripped ? 0 : deadline);
        }

        private string LogFloodDetail()
        {
            return "more than " + state.logLimit + " log messages in one test";
        }

        private static void CollectTests(ITestResultAdaptor result, List<ITestResultAdaptor> tests)
        {
            if (!result.Test.IsSuite)
            {
                tests.Add(result);
                return;
            }

            foreach (ITestResultAdaptor child in result.Children)
            {
                CollectTests(child, tests);
            }
        }

        private static string ReadOrEmpty(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private sealed class Callbacks : IErrorCallbacks
        {
            private readonly MutationSession session;

            public Callbacks(MutationSession session)
            {
                this.session = session;
            }

            public void RunStarted(ITestAdaptor testsToRun)
            {
                session.Guarded(session.OnRunStarted);
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                session.Guarded(() => session.OnRunFinished(result));
            }

            public void OnError(string message)
            {
                session.Guarded(() => session.OnRunFailed(message));
            }

            public void TestStarted(ITestAdaptor test)
            {
                session.Guarded(() => session.OnTestStarted(test));
            }

            public void TestFinished(ITestResultAdaptor result)
            {
                session.Guarded(() => session.OnTestFinished(result));
            }
        }
    }
}
