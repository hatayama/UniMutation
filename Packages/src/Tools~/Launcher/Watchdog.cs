using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Launches the Unity Editor for a mutation session and relaunches it until the runner writes its done marker. It
    /// kills the Editor, with every process it started, when the runner's heartbeat goes stale, when they use more memory
    /// than the limit together, or when the runner never starts. Before each relaunch it writes how the Editor ended to the
    /// session's last-exit file, which the next Editor reads to record the mutant that was running.
    /// </summary>
    /// <remarks>
    /// Exit codes: 0 the runner wrote its done marker, or the target was prepared and the settings stop there; 2 three
    /// launches in a row made no progress; 4 the runner stopped with a fatal error; 6 the Editor did not start the
    /// runner, three times in a row when it crashed or mutants had already run, not counting the times when the computer
    /// slept meanwhile; 7 the project's files could not be restored; 130 it was asked to stop. On 2, 4 and 6 the project's
    /// files are restored first, and on 130 when the session cannot go on.
    /// </remarks>
    internal sealed class Watchdog
    {
        public const int Done = 0;
        public const int NoProgress = 2;
        public const int Fatal = 4;
        public const int NotStarted = 6;
        public const int NotRestored = 7;
        public const int Stopped = 130;

        // Three launches without progress means the same failure repeats; relaunching again would loop forever.
        private const int NoProgressLimit = 3;
        private const int PollMilliseconds = 2000;
        private const int StopPollMilliseconds = 100;
        private const int DoneExitSeconds = 60;

        // The Editor exits with these before the runner starts mutants (see RunnerExitCodes in the Editor).
        private const int PreparedExitCode = 5;
        private const int FatalExitCode = 4;

        private readonly WatchdogSettings settings;
        private readonly SessionFiles session;
        private readonly WatchdogLog log;
        private readonly StopRequest stop;
        private readonly Func<long> unixSeconds;

        /// <param name="settings">What to launch, and the limits.</param>
        /// <param name="errors">Where the log goes besides its file.</param>
        /// <param name="stop">Ends the session when it is requested.</param>
        /// <param name="unixSeconds">Tells the time in whole Unix seconds, like the time of a file.</param>
        public Watchdog(WatchdogSettings settings, TextWriter errors, StopRequest stop, Func<long> unixSeconds)
        {
            this.settings = settings;
            this.stop = stop;
            this.unixSeconds = unixSeconds;
            session = new SessionFiles(settings.ProjectRoot);
            Directory.CreateDirectory(settings.OutputDirectory);
            log = new WatchdogLog(settings.OutputDirectory, errors);
        }

        /// <summary>
        /// The log of the last Editor this watchdog launched, or empty when it launched none or the last launch failed.
        /// The output folder can also hold the logs of an earlier watchdog or launch, which say nothing about why the run
        /// ended.
        /// </summary>
        public string LastLog { get; private set; } = "";

        /// <summary>
        /// Watches Editors until the session ends and returns the exit code described on the class.
        /// </summary>
        public int Run()
        {
            // Continue the attempt numbers of an earlier watchdog on the same output folder, so its Editor logs are kept.
            int attempt = 0;
            while (File.Exists(AttemptLogPath(attempt + 1)))
            {
                attempt++;
            }

            bool lockRetried = false;
            int noProgress = 0;
            log.Line("start: stale " + settings.StaleSeconds + "s, grace " + settings.GraceSeconds + "s, memory "
                + settings.MemoryLimitMb + " MB, stop after prepare " + (settings.StopAfterPrepare ? "1" : "0"));
            while (!stop.IsRequested)
            {
                attempt++;
                string attemptLog = AttemptLogPath(attempt);
                int before = session.Recorded();
                // A heartbeat left by the previous Editor could be newer than this launch by the second and pass for this one's.
                if (File.Exists(session.HeartbeatPath))
                {
                    FileRetry.Run(() => File.Delete(session.HeartbeatPath));
                }

                long startedAt = unixSeconds();
                WakeTime wake = new WakeTime(startedAt);
                Process? editor = Launch(attemptLog);
                if (editor == null)
                {
                    LastLog = "";
                    log.Line("the runner did not start");
                    return Finish(NotStarted);
                }

                LastLog = attemptLog;

                int code;
                string reason;
                bool seenHeartbeat;
                using (editor)
                {
                    log.Line("attempt " + attempt + ": pid " + editor.Id + ", results " + before);
                    reason = Watch(editor, startedAt, wake, out seenHeartbeat);
                    editor.WaitForExit();
                    code = editor.ExitCode;
                    // It can have ended right after the computer woke up.
                    LookAtTheTime(wake);
                }

                // An Editor that writes its heartbeat and ends within one poll is gone before the loop has looked.
                if (session.HeartbeatSeconds() >= startedAt)
                {
                    seenHeartbeat = true;
                }

                int after = session.Recorded();
                // The preparing launch exits with 5 once the mutated sources are in place, before the runner writes a heartbeat.
                bool prepared = reason == "exited" && code == PreparedExitCode && !seenHeartbeat;
                // Every run has such a launch, and its code would read as a failure.
                log.Line(prepared
                    ? "attempt " + attempt + " prepared the mutated sources"
                        + (settings.StopAfterPrepare ? "" : "; launching Unity again to run the tests")
                    : "attempt " + attempt + " ended: code " + code + ", reason " + reason + ", heartbeat "
                        + (seenHeartbeat ? "true" : "false") + ", results " + after);

                if (File.Exists(session.DonePath))
                {
                    log.Line("done");
                    return Done;
                }

                // An Editor that ended because of the stop says nothing about what was running in it.
                if (stop.HasEndedEditor())
                {
                    break;
                }

                if (prepared)
                {
                    if (settings.StopAfterPrepare)
                    {
                        log.Line("prepared; stopping before the mutants run");
                        return Done;
                    }

                    noProgress = after > before ? 0 : noProgress + 1;
                    if (noProgress >= NoProgressLimit)
                    {
                        return GiveUp(noProgress);
                    }

                    lockRetried = false;
                    continue;
                }

                if (reason == "exited" && code == FatalExitCode)
                {
                    log.Line("the runner stopped with a fatal error");
                    return Finish(Fatal);
                }

                if (seenHeartbeat)
                {
                    // The Editor froze, ran out of memory or crashed in the middle of a mutant; the next Editor records it.
                    string lastExit = "code=" + code + " reason=" + reason + "\n";
                    FileRetry.Run(() => File.WriteAllText(session.LastExitPath, lastExit));
                    noProgress = after > before ? 0 : noProgress + 1;
                    if (noProgress >= NoProgressLimit)
                    {
                        return GiveUp(noProgress);
                    }

                    lockRetried = false;
                    continue;
                }

                bool locked = reason == "exited" && ProjectLock.IsLockedError(attemptLog);
                if (locked && !lockRetried)
                {
                    lockRetried = true;
                    log.Line("the project is still open in another Editor -> wait 5s and launch again");
                    stop.WaitFor(ProjectLock.ReleaseMilliseconds);
                    attempt--;
                    continue;
                }

                // Every launch after the preparing one writes a heartbeat before it runs anything, so none means it never started.
                log.Line("the runner did not start");
                if (wake.HasSlept && !IsHalfPrepared(after))
                {
                    // Unity gives up when a part of it has not answered for too long, and a sleep can look like that.
                    log.Line("the computer slept meanwhile -> launch again");
                    lockRetried = false;
                    continue;
                }

                noProgress++;
                // Unity aborts, which looks like a crash, when the project is open in another Editor. That one stays open however often
                // this one is launched.
                bool crashed = reason == "exited" && EditorExit.IsCrash(code) && !locked;
                if (noProgress >= NoProgressLimit || !MayStartNextTime(after, crashed))
                {
                    return Finish(NotStarted);
                }

                // The last-exit file stays, because no Editor has read it.
                lockRetried = false;
            }

            log.Line("stopped");
            // A session that was not prepared to the end cannot go on, so its files are of no use mutated.
            return session.Recorded() < 0 ? Finish(Stopped) : Stopped;
        }

        /// <summary>
        /// Whether the runner may start with the next launch when this Editor did not start it.
        /// </summary>
        private bool MayStartNextTime(int recorded, bool crashed)
        {
            // Mutants have run, so the project compiles and the Editor failed for a reason of its own, such as a hang while it
            // started. Giving up would throw their results away.
            if (recorded > 0)
            {
                return true;
            }

            // An Editor that cannot compile the project ends with a code of its own, and would do so again. A crash can be over with
            // the next launch.
            return crashed && !IsHalfPrepared(recorded);
        }

        /// <summary>
        /// Whether an Editor has ended in the middle of the preparation. That leaves files half changed, which the next Editor refuses.
        /// </summary>
        private bool IsHalfPrepared(int recorded)
        {
            return recorded < 0 && File.Exists(session.ManifestPath);
        }

        /// <summary>
        /// Returns the time now. Has to be called at each look at the Editor.
        /// </summary>
        private long LookAtTheTime(WakeTime wake)
        {
            long now = unixSeconds();
            long slept = wake.Look(now);
            if (slept > 0)
            {
                log.Line("nothing ran for " + slept + "s, as when the computer sleeps; the time limits start again");
            }

            return now;
        }

        private string AttemptLogPath(int attempt)
        {
            return EditorLog.AttemptPath(settings.OutputDirectory, attempt);
        }

        private Process? Launch(string attemptLog)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(settings.Unity) { UseShellExecute = false };
            foreach (string argument in settings.UnityArguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            startInfo.ArgumentList.Add("-logFile");
            startInfo.ArgumentList.Add(attemptLog);
            try
            {
                return Process.Start(startInfo);
            }
            catch (Win32Exception exception)
            {
                log.Line("could not launch " + settings.Unity + ": " + exception.Message);
                return null;
            }
        }

        /// <summary>
        /// Polls the Editor until it ends or is killed, and returns why it ended: exited, startup-timeout, stale, memory or stopped.
        /// </summary>
        private string Watch(Process editor, long startedAt, WakeTime wake, out bool seenHeartbeat)
        {
            seenHeartbeat = false;
            long doneAt = 0;
            while (!WaitForExit(editor))
            {
                if (stop.IsRequested)
                {
                    ProcessTree.Kill(editor);
                    return "stopped";
                }

                long now = LookAtTheTime(wake);
                if (File.Exists(session.DonePath))
                {
                    doneAt = doneAt == 0 ? now : doneAt;
                    if (now - doneAt <= DoneExitSeconds)
                    {
                        continue;
                    }

                    // The runner exits by itself right after the marker; a process still there after a minute is stuck.
                    ProcessTree.Kill(editor);
                    return "exited";
                }

                // Read before the time of the heartbeat: when the runner writes a new one at this moment, the file can be empty, but its
                // time is new then.
                long staleSeconds = (long)settings.StaleSeconds + session.ExtraSeconds();
                long heartbeat = session.HeartbeatSeconds();
                if (heartbeat >= startedAt)
                {
                    seenHeartbeat = true;
                }

                long silence = now - Math.Max(heartbeat, wake.Latest);
                if (!seenHeartbeat && silence > settings.GraceSeconds)
                {
                    log.Line("no heartbeat after " + silence + "s -> kill " + editor.Id);
                    ProcessTree.Kill(editor);
                    return "startup-timeout";
                }

                if (seenHeartbeat && silence > staleSeconds)
                {
                    log.Line("heartbeat is " + silence + "s old, more than " + staleSeconds + "s -> kill " + editor.Id);
                    ProcessTree.Kill(editor);
                    return "stale";
                }

                if (seenHeartbeat)
                {
                    long memoryMb = ProcessMemory.FamilyMb(editor);
                    if (memoryMb > settings.MemoryLimitMb)
                    {
                        log.Line("the Editor and the processes it started use " + memoryMb + " MB -> kill " + editor.Id);
                        ProcessTree.Kill(editor);
                        return "memory";
                    }
                }
            }

            return "exited";
        }

        /// <summary>
        /// Waits until it is time for the next look at the Editor, and returns true when it has ended. A stop ends the wait.
        /// </summary>
        private bool WaitForExit(Process editor)
        {
            for (int waited = 0; waited < PollMilliseconds && !stop.IsRequested; waited += StopPollMilliseconds)
            {
                if (editor.WaitForExit(StopPollMilliseconds))
                {
                    return true;
                }
            }

            return false;
        }

        private int GiveUp(int noProgress)
        {
            log.Line(noProgress + " launches in a row made no progress -> give up");
            return Finish(NoProgress);
        }

        /// <summary>
        /// Ends with the given code once the project's files are back, or with 7 when they could not be put back.
        /// </summary>
        private int Finish(int code)
        {
            if (!Restorer.RestoreIfNeeded(session, log))
            {
                log.Line("the project's files were not restored -> exit 7");
                return NotRestored;
            }

            log.Line("exit " + code);
            return code;
        }
    }
}
