using System;
using System.Reflection;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Counts the log messages of each test and stops a run in which one writes more than the limit, since a mutant that
    /// logs in a loop fills the Editor's memory and the log file long before any deadline.
    /// </summary>
    internal sealed class LogGuard
    {
        private static readonly LogType[] GuardedTypes = { LogType.Log, LogType.Warning, LogType.Error, LogType.Assert, LogType.Exception };

        private readonly int limit;
        private readonly SwitchAccess switchAccess;
        private readonly MethodInfo clearConsole;
        private readonly StackTraceLogType[] originalStackTraces;
        private int count;
        private int inConsole;
        private volatile bool followsTimeout;
        private volatile bool tripped;
        private bool installed;

        private LogGuard(int limit, SwitchAccess switchAccess, MethodInfo clearConsole, StackTraceLogType[] originalStackTraces)
        {
            this.limit = limit;
            this.switchAccess = switchAccess;
            this.clearConsole = clearConsole;
            this.originalStackTraces = originalStackTraces;
        }

        /// <summary>Whether a test of the current run wrote more log messages than the limit.</summary>
        public bool Tripped => tripped;

        /// <summary>
        /// Whether a guard in the mutated code had fired before that, so the test did not end in time. What still runs around it, such as a
        /// handler of the update, then throws the guard's exception each time, and those messages alone go over the limit.
        /// </summary>
        public bool FollowsTimeout => followsTimeout;

        /// <summary>
        /// Starts counting log messages and turns off their stack traces.
        /// </summary>
        /// <exception cref="InvalidOperationException">The Editor has no way to clear its console.</exception>
        public static LogGuard Install(int limit, SwitchAccess switchAccess)
        {
            if (limit <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(limit), limit, "The log limit must be positive.");
            }

            Type logEntries = typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries");
            MethodInfo clearConsole = logEntries?.GetMethod(
                "Clear", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (clearConsole == null)
            {
                throw new InvalidOperationException("UnityEditor.LogEntries.Clear is not in this Editor.");
            }

            StackTraceLogType[] originalStackTraces = new StackTraceLogType[GuardedTypes.Length];
            for (int index = 0; index < GuardedTypes.Length; index++)
            {
                originalStackTraces[index] = Application.GetStackTraceLogType(GuardedTypes[index]);
            }

            LogGuard guard = new LogGuard(limit, switchAccess, clearConsole, originalStackTraces);
            // Collecting a stack trace for every message is what makes a flood slow; the setting lasts only until the
            // Editor exits, so every launch sets it again.
            foreach (LogType type in GuardedTypes)
            {
                Application.SetStackTraceLogType(type, StackTraceLogType.None);
            }

            Application.logMessageReceivedThreaded += guard.OnLog;
            guard.installed = true;
            return guard;
        }

        /// <summary>
        /// Starts counting from zero for a new run, and empties the console so the previous runs' messages do not
        /// stay in memory.
        /// </summary>
        public void ResetForRun()
        {
            Interlocked.Exchange(ref count, 0);
            tripped = false;
            followsTimeout = false;
            ClearConsole();
        }

        /// <summary>
        /// Starts counting from zero for the next test. A run in which a test went over the limit stays tripped.
        /// </summary>
        public void ResetForTest()
        {
            inConsole += Interlocked.Exchange(ref count, 0);
            // Not for every test, because a test may read what its fixture logged. The limit keeps the memory bounded.
            if (inConsole > limit)
            {
                ClearConsole();
            }
        }

        /// <summary>Stops counting and puts the stack trace settings back.</summary>
        public void Uninstall()
        {
            if (!installed)
            {
                return;
            }

            installed = false;
            Application.logMessageReceivedThreaded -= OnLog;
            for (int index = 0; index < GuardedTypes.Length; index++)
            {
                Application.SetStackTraceLogType(GuardedTypes[index], originalStackTraces[index]);
            }
        }

        private void ClearConsole()
        {
            clearConsole.Invoke(null, null);
            inConsole = 0;
        }

        // Runs on whichever thread logged, so it only touches thread-safe state, and it never logs or throws: either
        // would send a message back into this handler.
        private void OnLog(string condition, string stackTrace, LogType type)
        {
            // Of the threads that log at the same moment, only one gets past this.
            if (Interlocked.Increment(ref count) != limit + 1 || tripped)
            {
                return;
            }

            try
            {
                followsTimeout = switchAccess.GuardFired;
                tripped = true;
                // A test flooding the log synchronously keeps the Editor's update from running, so the runner cannot
                // cancel it from outside. A past deadline makes the next guard in the mutated code stop it instead.
                switchAccess.SetDeadline(0);
            }
            catch (Exception)
            {
                // The runner records the flood when the run ends or is cancelled.
                tripped = true;
            }
        }
    }
}
