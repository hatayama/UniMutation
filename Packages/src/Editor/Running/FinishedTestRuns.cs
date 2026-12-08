using System;
using System.Reflection;
using UnityEditor;
using UnityEngine.TestTools;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Lets go of the test runs that have finished. Each EditMode run of the test framework adds a handler to two static
    /// events and never takes them back, and the handlers keep the whole run in memory, with an object for every test of the
    /// project. Over thousands of mutants that came to many gigabytes, and every run got slower, because Unity goes through
    /// all that memory before and after each of them.
    /// </summary>
    internal sealed class FinishedTestRuns
    {
        private const string CallbacksTypeName = "UnityEngine.TestRunner.NUnitExtensions.Runner.EditModeTestCallbacks";
        private const string RestoringName = "RestoringTestContext";
        private const string ReloadHandlerName = "OnBeforeAssemblyReload";
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly PropertyInfo restoring;

        private FinishedTestRuns(PropertyInfo restoring)
        {
            this.restoring = restoring;
        }

        /// <summary>
        /// Finds the event that leads to the finished runs, or returns null when this test framework has no such event. The
        /// runs then stay in memory, which costs time but changes no result.
        /// </summary>
        public static FinishedTestRuns ResolveOrNull()
        {
            PropertyInfo property = typeof(UnityTestAttribute).Assembly.GetType(CallbacksTypeName)?.GetProperty(RestoringName, AnyStatic);
            return property != null && property.PropertyType == typeof(Action) ? new FinishedTestRuns(property) : null;
        }

        /// <summary>
        /// Takes back the handlers of all runs. Only call it while no tests run: a run needs its own handlers until it ends.
        /// </summary>
        public void Release()
        {
            Action handlers = (Action)restoring.GetValue(null);
            if (handlers == null)
            {
                return;
            }

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                // The run behind the handler added the second one itself, to an event that does not show its handlers.
                // An equal delegate takes it back.
                Delegate reload = handler.Target == null
                    ? null
                    : Delegate.CreateDelegate(typeof(AssemblyReloadEvents.AssemblyReloadCallback), handler.Target, ReloadHandlerName, false, false);
                if (reload != null)
                {
                    AssemblyReloadEvents.beforeAssemblyReload -= (AssemblyReloadEvents.AssemblyReloadCallback)reload;
                }
            }

            restoring.SetValue(null, null);
        }
    }
}
