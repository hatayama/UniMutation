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
    /// Runs the planned mutants in this Editor: first all the tests against the original code, then, against one mutant after
    /// another, the tests that run its code, or the rounds of a search for useless tests. The state is saved after every step so
    /// that a relaunched Editor continues where this one stopped, and the Editor exits when everything is done or the session
    /// cannot go on.
    /// </summary>
    internal sealed class MutationSession
    {
        private const string LogPrefix = "[UniMutation] ";
        private const string TestRunnerAssembly = "UnityEditor.TestRunner";
        private const string TooLongDetail = "a test ran too long";
        private const int FailedTestsInMessage = 10;
        // The kind of guard that the reports show for a test that had to be woken from a wait.
        private const string WaitKind = "Wait";
        // A wait is ended a little after its limit, and the test then needs a moment to end. The run has to last that much longer, or it
        // would be cancelled although the guard has just let it go on.
        private const double AfterWaitSeconds = 1;
        // Tests that failed without a mutant only run again when what has failed them had this many seconds to end.
        private const double SecondChancePatience = 1;
        // An error that an earlier mutant left behind can stop the test framework, and the new Editor that goes on then takes long to start.
        // But with much memory in use, a clean-up before each mutant would take as long as the tests. A search does not rest, because it
        // only cleans up before a round, which has many tests.
        private const double RestBetweenMutants = 9;

        private readonly SessionState state;
        private readonly SessionPaths paths;
        private readonly SwitchAccess switchAccess;
        private readonly TestJobs testJobs;
        private readonly FinishedTestRuns finishedRuns = FinishedTestRuns.ResolveOrNull();
        private readonly TickHandlers tickHandlers = TickHandlers.ResolveOrNull();
        private readonly LogGuard logGuard;
        private readonly WaitGuard waitGuard;
        private readonly GuardDeadline guardDeadline;
        private readonly Heartbeat heartbeat;
        private readonly TestRunnerApi api;
        private readonly int reachSize;
        private readonly IdleWatch idleWatch;
        private readonly Aftermath aftermath;
        private readonly Standstill standstill = Standstill.Watch();
        private readonly FailureSource failureSource;
        private readonly RunFailures failures;
        // By the id of each test, its name in the results. When a test starts, the framework numbers the ones that share a name.
        private readonly Dictionary<string, string> nameById = new Dictionary<string, string>();
        // Where the running code marks the mutants it passes, by id, while mutants are on. The baseline has marks of its own.
        private readonly bool[] passedMutants;
        private readonly CodeThatRunsOnce codeThatRunsOnce = new CodeThatRunsOnce();
        // What the Editor reaches again and again without any test. Null until a search has watched it.
        private bool[] reachedIdle;
        private ReachRecorder recorder;
        private string[] baselineNames = Array.Empty<string>();
        // Null until the framework has listed the tests, which it does in the first run of each launch.
        private TestTree testTree;
        // How many tests of it the last run was given.
        private int given;
        private TestReach reach;
        private SearchRun search;
        private TestSelection selection;
        private bool running;
        // Whether the tests of the next mutant have already run with it, without a result that counts.
        private bool runsAgain;
        private bool exiting;
        private string runGuid = "";
        private Stopwatch runClock = new Stopwatch();
        // Since the first try to cancel the run.
        private Stopwatch cancelClock = new Stopwatch();
        private RunDeadline runDeadline;
        private double runLimitSeconds = double.PositiveInfinity;
        // What the tests of the mutant have left. A round has none, as each of its tests has a result, and so a limit, of its own.
        private TestBudget budget = new TestBudget(double.PositiveInfinity);
        // Null except while a search records what each test reaches.
        private ReachTurns turns;
        // How many mutants, or rounds of a search, this Editor has started.
        private int started;

        private MutationSession(
            SessionState state, SessionPaths paths, SwitchAccess switchAccess, TestJobs testJobs, LogGuard logGuard, WaitGuard waitGuard,
            TestRunnerApi api)
        {
            this.state = state;
            this.paths = paths;
            this.switchAccess = switchAccess;
            this.testJobs = testJobs;
            this.logGuard = logGuard;
            this.waitGuard = waitGuard;
            this.api = api;
            guardDeadline = new GuardDeadline(state.guardSeconds * Stopwatch.Frequency);
            failureSource = FailureSource.FromLoaded(state.targetAssemblies, state.testAssemblies);
            failures = new RunFailures(failureSource);
            reachSize = state.catalog.Select(mutant => mutant.id).DefaultIfEmpty(-1).Max() + 1;
            passedMutants = new bool[reachSize];
            Stopwatch clock = Stopwatch.StartNew();
            heartbeat = new Heartbeat(paths.HeartbeatPath, () => clock.Elapsed.TotalSeconds);
            idleWatch = new IdleWatch(switchAccess.ExchangeReached, reachSize, () => clock.Elapsed.TotalSeconds);
            aftermath = new Aftermath(
                () => clock.Elapsed.TotalSeconds, new Garbage().Collect, state.findUselessTests ? 0 : RestBetweenMutants);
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
            string recorded = PreviousExitRecording.Record(state, ReadOrEmpty(paths.LastExitPath), ReadOrEmpty(paths.CurrentTestPath));
            if (recorded != "")
            {
                Debug.Log(LogPrefix + recorded);
            }

            DeleteIfExists(paths.LastExitPath);
            DeleteIfExists(paths.CurrentTestPath);
            state.phase = SessionState.Running;
            SessionStore.Save(paths, state);
            Debug.Log(LogPrefix + "attempt " + state.attempt + ": " + ProgressOf(state));

            SwitchAccess switchAccess = SwitchAccess.Resolve(state.switches);
            TestJobs testJobs = TestJobs.Resolve();
            LogGuard logGuard = LogGuard.Install(state.logLimit, switchAccess);
            WaitGuard waitGuard = WaitGuard.Install(WaitGuard.IsWaiting, () => switchAccess.RecordGuard(WaitKind));
            TestRunnerApi api = ScriptableObject.CreateInstance<TestRunnerApi>();
            // Nothing else references the object, and Unity unloads unreferenced objects when assets are unloaded.
            api.hideFlags = HideFlags.HideAndDontSave;
            MutationSession session = new MutationSession(state, paths, switchAccess, testJobs, logGuard, waitGuard, api);
            api.RegisterCallbacks(new Callbacks(session));
            EditorApplication.update = UpdateHandlers.Arrange(EditorApplication.update, session.Tick, TestRunnerAssembly, null, null);
        }

        private static string ProgressOf(SessionState state)
        {
            return state.findUselessTests
                ? state.results.Count + " results"
                : state.nextIndex + " of " + state.plan.Count + " mutants done";
        }

        // Whether an earlier launch of this search has run all the tests without mutants.
        private bool ContinuesSearch => state.findUselessTests && state.baselineTotal >= 0;

        // Whether the first run of this launch runs no test and only makes the framework list them, because the first tests to run
        // have to be chosen from the list.
        private bool OnlyListsTests => testTree == null && ContinuesSearch;

        private void Tick()
        {
            Guarded(TickBody);
        }

        private void TickBody()
        {
            heartbeat.WriteThrottled();
            // The framework takes its step right after this.
            turns?.StepStarts();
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
                // A test that waits for frames seems to run what the Editor runs again and again without any test, so a search has to
                // know that before.
                if (state.findUselessTests && reachedIdle == null)
                {
                    reachedIdle = idleWatch.ReachedOrNull();
                    if (reachedIdle != null)
                    {
                        Debug.Log(LogPrefix + "the Editor reaches " + reachedIdle.Count(isReached => isReached) + " mutants without any test");
                    }

                    return;
                }

                StartBaseline();
                return;
            }

            bool runsFailedAgain = search != null && search.RunsFailedAgain;
            if (!aftermath.IsOver(runsFailedAgain ? SecondChancePatience : 0))
            {
                return;
            }

            if (search != null)
            {
                StartNextRound();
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

            StartRun(SessionState.Baseline, baselineNames);
        }

        private void StartNextRound()
        {
            string[] testNames = search.StartRoundOrNull();
            if (testNames == null)
            {
                Finish();
                return;
            }

            StartRun(SessionState.Round, testNames);
        }

        private void StartNextMutant()
        {
            while (state.nextIndex < state.plan.Count)
            {
                int id = state.plan[state.nextIndex];
                selection = reach.SelectFor(id);
                bool runsOnce = selection.Count > 0 && codeThatRunsOnce.Includes(id, selection.Names);
                if (selection.Count > 0 && !runsOnce)
                {
                    StartRun(id, selection.Names);
                    return;
                }

                // Saved with the next mutant that runs; an Editor that stops before then comes to the same result again.
                string outcome = runsOnce ? RunnerOutcome.RunsOnce : RunnerOutcome.NoCoverage;
                PlanProgress.Add(state, new MutantResultData { id = id, outcome = outcome, total = 0, passed = 0 });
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

            if (overLog)
            {
                Cancel(HasFloodedLog ? SessionState.CancelLogFlood : SessionState.CancelRunDeadline);
                return;
            }

            if (overTime)
            {
                Cancel(SessionState.CancelRunDeadline);
            }
        }

        // No names runs the tests that the user has chosen.
        private void StartRun(int id, string[] testNames)
        {
            failures.Clear();
            bool followsMutant = id != SessionState.Baseline && started > 0;
            // Saved before the tests start, so an Editor that freezes on this mutant leaves its id on disk. The end of a round has
            // saved the state as the next one needs it.
            if (state.currentId != id || state.currentFollowsMutant != followsMutant)
            {
                state.currentId = id;
                state.currentCancelReason = "";
                state.currentFollowsMutant = followsMutant;
                SessionStore.Save(paths, state);
            }

            if (id != SessionState.Baseline)
            {
                started += 1;
                Array.Clear(passedMutants, 0, passedMutants.Length);
                switchAccess.ExchangeReached(passedMutants);
            }

            Debug.Log(LogPrefix + NameOf(id, testNames.Length) + " started");
            standstill.RunStarts();
            // In a round the mutants are switched on test by test.
            switchAccess.SetActiveId(id == SessionState.Round ? SearchRound.NoMutant : id);
            switchAccess.SetGuardsEnabled(true);
            switchAccess.ResetGuard();
            logGuard.ResetForRun();
            File.WriteAllText(paths.CurrentTestPath, "");
            running = true;
            budget = new TestBudget(MeasuresTimes ? double.PositiveInfinity : runDeadline.SecondsFor(testNames) + AfterWaitSeconds);
            runClock = Stopwatch.StartNew();
            LimitStartOfRun();
            LimitWaits();
            runGuid = Execute(testNames);
            // The framework has just added its handler behind those of the project.
            ArrangeHandlers();
        }

        private string Execute(string[] testNames)
        {
            if (testTree == null && !OnlyListsTests)
            {
                return api.Execute(new ExecutionSettings(new Filter
                {
                    testMode = TestMode.EditMode,
                    assemblyNames = state.testAssemblies,
                    groupNames = state.testFilters,
                }));
            }

            // Not by the names, because the framework compares each of them with every test of the project, several times per run. That
            // takes far longer than the tests themselves when there are many.
            string guid = api.Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.EditMode,
                categoryNames = new[] { TestTree.Category },
            }));
            // None of the tests has the category as long as the framework makes the list itself.
            if (!OnlyListsTests)
            {
                given = testTree.Keep(testNames);
                testJobs.SetTests(testTree.Root);
            }

            return guid;
        }

        // Whether this run records what each test reaches apart from what the handlers of the project reach.
        private bool SetsHandlersApart => reach == null && state.findUselessTests;

        // Puts the session's handlers of the update and the tick in place. Unity raises the tick apart from the update, also
        // while a test runs, so its handlers are set apart in the same way.
        private void ArrangeHandlers()
        {
            if (!SetsHandlersApart)
            {
                EditorApplication.update = UpdateHandlers.Arrange(EditorApplication.update, Tick, TestRunnerAssembly, null, null);
                tickHandlers?.Enclose(this, null, null);
                return;
            }

            EditorApplication.update = UpdateHandlers.Arrange(EditorApplication.update, Tick, TestRunnerAssembly, OnHandlersStart, OnHandlersEnd);
            tickHandlers?.Enclose(this, OnTickStarts, OnTickEnds);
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

            string detail = "the test framework stopped before it had the results of the tests: " + message;
            if (standstill.RunEnds())
            {
                DropRun();
                GoOnInNewEditor("the test framework stopped (" + detail + ")");
                return;
            }

            if (state.currentId == SessionState.Baseline)
            {
                throw new FatalSessionException("baseline failed: " + detail);
            }

            if (state.currentId == SessionState.Round)
            {
                search.Stop(RunnerOutcome.RuntimeError, detail);
                SaveRound();
                GoOnInNewEditor("the test framework stopped (" + detail + ")");
                return;
            }

            if (!state.currentFollowsMutant)
            {
                RecordAndAdvance(EndMutant(RunnerOutcome.RuntimeError, -1, -1, "", detail));
                return;
            }

            // Something that an earlier mutant left behind, such as a task that throws later, stops the framework too. The new Editor runs
            // the mutant first.
            LeaveInPlan("has no result after other mutants; running it again (" + detail + ")");
            GoOnInNewEditor("the test framework stopped");
        }

        // Nothing of the run that has ended counts, because the Editor stood still meanwhile. The same tests run again on a later update.
        private void DropRun()
        {
            const string Reason = "ran while the Editor stood still, as when the computer sleeps; running it again";
            switchAccess.SetActiveId(SearchRound.NoMutant);
            waitGuard.Off();
            // Not the recorder, because what the tests have reached still counts: some code only runs once in each Editor.
            turns = null;
            if (state.currentId == SessionState.Round)
            {
                Debug.Log(LogPrefix + "round " + started + " " + Reason);
                search.Drop();
                SaveRound();
                return;
            }

            LeaveInPlan(Reason);
            running = false;
        }

        // What has run stays the next one, because the run says nothing about it.
        private void LeaveInPlan(string reason)
        {
            Debug.Log(LogPrefix + NameOf(state.currentId, 0) + " " + reason);
            state.currentId = SessionState.NothingRunning;
            SessionStore.Save(paths, state);
        }

        // The handlers of the project, those of the update and those of the tick, run between two of these each.
        private void OnHandlersStart()
        {
            turns?.HandlersStart();
        }

        private void OnHandlersEnd()
        {
            turns?.HandlersEnd();
        }

        private void OnTickStarts()
        {
            turns?.TickStarts();
        }

        private void OnTickEnds()
        {
            turns?.TickEnds();
        }

        // The recording starts here, after the framework has listed the tests. It does that once per launch, so the code
        // that only the sources of test cases run is in the same place as the code that only runs while the Editor loads:
        // it is over before a mutant is switched on, and no test can detect one there.
        private void OnRunStarted()
        {
            if (running)
            {
                LimitStartOfRun();
            }

            if (running && state.currentId == SessionState.Baseline)
            {
                // In a search, a setup that every test shares would make each of them meet its mutants, which takes as long as all
                // the tests every time and tells nothing about a single one.
                recorder = recorder ?? new ReachRecorder(reachSize, !state.findUselessTests);
                if (state.findUselessTests)
                {
                    recorder.RanWithoutTests(reachedIdle);
                    turns = new ReachTurns(recorder, switchAccess.ExchangeReached, reachSize);
                }

                TakeReached();
            }
        }

        private void StopRecording()
        {
            recorder = null;
            turns = null;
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
                LimitStep(guardDeadline.SuiteChanged(Stopwatch.GetTimestamp()));
                if (state.currentId == SessionState.Round)
                {
                    search.SuiteStarted(test.FullName);
                    SwitchToRunning();
                }

                LimitWaits();
                return;
            }

            recorder?.TestStarted(TakeReached());
            logGuard.ResetForTest();
            // The deadline is per test: a test the guard stopped must not make the following tests trip it too.
            LimitStep(guardDeadline.TestStarted(test.FullName, Stopwatch.GetTimestamp()));
            string name = nameById.TryGetValue(test.Id, out string known) ? known : test.FullName;
            if (state.currentId != SessionState.Round)
            {
                // When the tests before it have used up the time, the next update cancels the run, and this one is not to blame for that.
                if (!budget.IsUsedUp)
                {
                    File.WriteAllText(paths.CurrentTestPath, name);
                }

                runLimitSeconds = budget.TestStarted(runClock.Elapsed.TotalSeconds);
                LimitWaits();
                return;
            }

            // Every test of a round has a result of its own, so the guard has to tell each of them apart.
            switchAccess.ResetGuard();
            search.TestStarted(name);
            SwitchToRunning();
            LimitWaits();
        }

        // Switches to the mutant that the round has on now. An Editor that freezes from here on leaves it on disk.
        private void SwitchToRunning()
        {
            File.WriteAllText(paths.CurrentTestPath, search.Running?.ToText() ?? "");
            switchAccess.SetActiveId(search.ActiveId);
        }

        private void OnTestFinished(ITestResultAdaptor result)
        {
            if (running)
            {
                long now = Stopwatch.GetTimestamp();
                LimitStep(result.Test.IsSuite ? guardDeadline.SuiteChanged(now) : guardDeadline.TestFinished(now));
                LimitWaits();
            }

            if (!result.Test.IsSuite)
            {
                budget.TestFinished(runClock.Elapsed.TotalSeconds);
            }

            if (running && state.currentId == SessionState.Round)
            {
                FinishInRound(result);
                return;
            }

            if (running && !result.Test.IsSuite && result.TestStatus == TestStatus.Failed)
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

            List<ITestResultAdaptor> tests = ResultTree.TestsOf(result);
            recorder.SuiteFinished(
                result.FullName, tests.Select(test => test.FullName), ResultTree.IsAboveFixtures(result.Test, tests), TakeReached());
        }

        private void FinishInRound(ITestResultAdaptor result)
        {
            if (result.Test.IsSuite)
            {
                search.SuiteFinished(result.FullName);
            }
            else
            {
                search.TestFinished(
                    ReportOf(result),
                    switchAccess.GuardFired ? switchAccess.GuardFiredKind ?? "" : null,
                    HasFloodedLog ? LogFloodDetail() : null);
            }

            switchAccess.SetActiveId(search.ActiveId);
            LimitWaits();
            if (logGuard.Tripped)
            {
                // The flood counts for the test that has just ended, and the round goes on.
                logGuard.ResetForRun();
            }
        }

        private static TestReport ReportOf(ITestResultAdaptor result)
        {
            return new TestReport
            {
                Id = result.Test.Id,
                FullName = result.FullName,
                Seconds = result.Duration,
                HasPassed = result.TestStatus == TestStatus.Passed,
                HasFailed = result.TestStatus == TestStatus.Failed,
                ResultState = result.ResultState,
                Message = result.Message,
                StackTrace = result.StackTrace,
            };
        }

        private void OnRunFinished(ITestResultAdaptor result)
        {
            // A cancelled run may still report; its mutant is already recorded.
            if (!running)
            {
                return;
            }

            if (standstill.RunEnds())
            {
                DropRun();
                return;
            }

            List<ITestResultAdaptor> tests = ResultTree.TestsOf(result);
            List<ITestResultAdaptor> failed = tests.Where(test => test.TestStatus == TestStatus.Failed).ToList();
            if (state.currentId == SessionState.Baseline)
            {
                bool onlyListed = OnlyListsTests;
                testTree = testTree ?? new TestTree(testJobs.Tests(), state.testAssemblies);
                if (onlyListed)
                {
                    // The next update runs the tests that are left.
                    StopRecording();
                    running = false;
                    return;
                }

                FinishBaseline(tests, failed.Select(test => test.FullName).ToArray());
                return;
            }

            if (state.currentId == SessionState.Round)
            {
                search.Complete(tests.Select(ReportOf));
                FinishRound();
                return;
            }

            // The results are complete, while the framework can report one test several times as the tests run.
            failures.Clear();
            failed.ForEach(test => failures.Add(test.FullName, test.ResultState, test.Message, test.StackTrace));
            int passed = tests.Count(test => test.TestStatus == TestStatus.Passed);
            OutcomeClassification classification = OutcomeClassifier.Classify(
                HasFloodedLog, switchAccess.GuardFired, switchAccess.GuardFiredKind, tests.Count, selection.Count, failures.Count,
                passedMutants[state.currentId]);
            if (classification.Outcome == RunnerOutcome.RunsOnce)
            {
                codeThatRunsOnce.Add(selection.Names, passedMutants);
            }

            string detail = classification.Outcome == RunnerOutcome.LogFlood ? LogFloodDetail() : classification.Detail;
            MutantResultData ended = EndMutant(classification.Outcome, tests.Count, passed, classification.GuardKind, detail);
            if (classification.Outcome == RunnerOutcome.Killed && failures.CanBeOfAnotherMutant && !runsAgain)
            {
                RunAgain();
                return;
            }

            RecordAndAdvance(ended);
        }

        // Something that an earlier mutant left behind, such as a task that has failed only now, can have logged the errors. It hardly ever
        // does so twice in a row, so what the tests do the second time counts.
        private void RunAgain()
        {
            LeaveInPlan("failed tests only because errors were logged; running it again");
            runsAgain = true;
            aftermath.EndRest();
            running = false;
        }

        private void FinishRound()
        {
            SaveRound();
            if (search.NeedsNewEditor)
            {
                string names = string.Join(", ", state.doubtful.Take(FailedTestsInMessage).Select(position => state.tests[position].fullName));
                GoOnInNewEditor("tests keep failing without a mutant" + (names == "" ? "" : ": " + names));
            }
        }

        // The next round starts on a later update, once the test framework has cleaned this one up.
        private void SaveRound()
        {
            switchAccess.SetActiveId(SearchRound.NoMutant);
            waitGuard.Off();
            Debug.Log(LogPrefix + "round " + started + " ended after " + runClock.Elapsed.TotalSeconds.ToString("F1") + " s; "
                + ProgressOf(state) + ", " + UselessTestSearch.TestsLeft(state.tests, state.results).Length + " tests left");
            // The state is already that of the next round, which saves writing it again. With an empty file nothing is to blame when
            // the Editor ends before then.
            File.WriteAllText(paths.CurrentTestPath, "");
            state.currentCancelReason = "";
            state.currentFollowsMutant = true;
            SessionStore.Save(paths, state);
            running = false;
        }

        private void FinishBaseline(List<ITestResultAdaptor> tests, string[] failed)
        {
            // A search that goes on has shown that the project can be tested, and runs only the tests that are left.
            if (!ContinuesSearch)
            {
                RequireTestable(tests, failed);
            }
            else if (tests.Count != given)
            {
                // The search would take a test that did not run for one that runs no mutated code.
                throw new FatalSessionException(
                    "baseline failed: the test framework ran " + tests.Count + " of the " + given + " tests that it was given");
            }

            if (logGuard.Tripped)
            {
                throw new FatalSessionException("baseline exceeded the log limit");
            }

            if (switchAccess.GuardFired)
            {
                throw new FatalSessionException("guard fired during baseline");
            }

            tests.ForEach(test => nameById[test.Test.Id] = test.FullName);
            if (state.baselineTotal < 0)
            {
                state.baselineTotal = tests.Count;
                state.tests = ResultTree.RecordsOf(tests, state.targetAssemblies);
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
                tests.Select(test => test.FullName), failedNames, switchAccess.ExchangeReached(null));
            StopRecording();
            CountReachedByTests();
            Dictionary<string, double> seconds = BaselineSeconds.Measure(
                tests.Select(test => (test.FullName, test.Duration)).ToList(), runClock.Elapsed.TotalSeconds);
            runDeadline = new RunDeadline(seconds, state.runSeconds);
            search = state.findUselessTests ? new SearchRun(state, reach, seconds, failureSource, passedMutants) : null;
            state.currentId = SessionState.NothingRunning;
            SessionStore.Save(paths, state);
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

        private void Cancel(string reason)
        {
            if (state.currentCancelReason != reason)
            {
                // Saved before cancelling: if the Editor freezes while stopping the run and the watchdog kills it, the
                // next Editor records this reason instead of the kill.
                state.currentCancelReason = reason;
                SessionStore.Save(paths, state);
                cancelClock = Stopwatch.StartNew();
            }

            if (TestRunnerApi.CancelTestRun(runGuid))
            {
                if (standstill.RunEnds())
                {
                    DropRun();
                    return;
                }

                bool flood = reason == SessionState.CancelLogFlood;
                string outcome = flood ? RunnerOutcome.LogFlood : RunnerOutcome.TimeoutRunDeadline;
                if (state.currentId == SessionState.Round)
                {
                    search.Stop(outcome, flood ? LogFloodDetail() : TooLongDetail);
                    FinishRound();
                    return;
                }

                RecordAndAdvance(EndMutant(
                    outcome, -1, -1, "", flood ? LogFloodDetail() : TooLongDetail));
                return;
            }

            // False means the run has not started yet or is already being cancelled; the next update tries again.
            // Not by the time of the run, which on Windows is over by hours when the computer has slept.
            if (cancelClock.Elapsed.TotalSeconds > state.runSeconds)
            {
                throw new FatalSessionException("CancelTestRun kept returning false for " + NameOf(state.currentId, 0));
            }
        }

        // Ends the mutant that is running and returns how it went.
        private MutantResultData EndMutant(string outcome, int total, int passed, string guardKind, string detail)
        {
            switchAccess.SetActiveId(SessionState.Baseline);
            waitGuard.Off();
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
            PlanProgress.Add(state, result);
            CountTried(result.outcome);
            Debug.Log(LogPrefix + "mutant " + state.currentId + " -> " + result.outcome);
            state.currentId = SessionState.NothingRunning;
            state.currentCancelReason = "";
            SessionStore.Save(paths, state);
            runsAgain = false;
            // The next mutant starts on a later update, once the test framework has cleaned this run up.
            running = false;
        }

        private void CountTried(string outcome)
        {
            // Some of the tests did not get to run when the mutant had to be stopped.
            if (!RunnerOutcome.IsComplete(outcome))
            {
                return;
            }

            // A test that a setup stopped did not run against the mutant.
            HashSet<string> ran = new HashSet<string>(selection.Names.Except(failures.Stopped));
            foreach (TestRecordData test in state.tests.Where(test => ran.Contains(test.fullName)))
            {
                test.TakeTried();
            }
        }

        private void Finish()
        {
            BeginExit();
            Debug.Log(LogPrefix + ProgressOf(state) + "; writing the reports");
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
                test.TakeReached(reach.MutantsOf(test.fullName).Count(planned.Contains));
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
            waitGuard.Uninstall();
        }

        private bool MeasuresTimes => state.currentId == SessionState.Baseline;

        // Not when the test had run for too long before, because that is the cause then.
        private bool HasFloodedLog => logGuard.Tripped && !logGuard.FollowsTimeout;

        private void LimitStartOfRun()
        {
            LimitStep(guardDeadline.RunStarted(Stopwatch.GetTimestamp(), MeasuresTimes));
        }

        // Sets the limits for a step that starts: a test, or what runs between two tests, such as a one-time setup.
        private void LimitStep(long deadlineOfGuard)
        {
            // After a log flood it stays in the past, so a later test that floods is stopped as well.
            switchAccess.SetDeadline(logGuard.Tripped ? 0 : deadlineOfGuard);
            heartbeat.StepStarts(ExtraSeconds);
            // Without mutants there is nothing to compare with yet. A test that never ends there is stopped by the framework's
            // own timeout, and a frozen Editor by the watchdog.
            runLimitSeconds = MeasuresTimes ? double.PositiveInfinity : runClock.Elapsed.TotalSeconds + StepSeconds + AfterWaitSeconds;
        }

        // How long a step may take with a mutant.
        private double StepSeconds => state.runSeconds + ExtraSeconds;

        // How much longer than usual a step may take because it is slow by itself. With a fixed limit every mutant that a slow test
        // passes would look detected.
        private double ExtraSeconds => MeasuresTimes
            ? Heartbeat.Unmeasured
            : guardDeadline.LongestWithoutMutant * RunDeadline.Slack / Stopwatch.Frequency;

        // Limits how long a step may wait on the main thread. The limit of the run does not help there, because nothing checks it while
        // the main thread waits. Without a mutant there is no limit: a test that waits forever there is a problem of the project, and
        // the watchdog reports it.
        private void LimitWaits()
        {
            bool isMutantOn = state.currentId == SessionState.Round ? search.ActiveId != SearchRound.NoMutant : state.currentId >= 0;
            if (isMutantOn)
            {
                waitGuard.Allow(StepSeconds);
                return;
            }

            waitGuard.Off();
        }

        private string NameOf(int id, int testCount)
        {
            switch (id)
            {
                case SessionState.Baseline:
                    return OnlyListsTests ? "list of the tests" : "baseline";
                case SessionState.Round:
                    return "round " + started + " of " + testCount + " tests";
                default:
                    return "mutant " + id;
            }
        }

        private string LogFloodDetail()
        {
            return "more than " + state.logLimit + " log messages in one test";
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
