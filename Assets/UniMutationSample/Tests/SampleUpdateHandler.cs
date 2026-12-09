using System;
using System.Reflection;
using UnityEditor;

namespace UniMutationSample.Tests
{
    /// <summary>
    /// Runs code of the sample all the time, whatever test is running, from the Editor's update and from its tick. Only for the
    /// E2E test that sets the variable, because the other runs would give that code to tests that do not use it.
    /// </summary>
    [InitializeOnLoad]
    public static class SampleUpdateHandler
    {
        static SampleUpdateHandler()
        {
            Register();
        }

        /// <summary>
        /// Adds the handlers, or moves them behind all the others when they are there already, as a project may do while the
        /// tests run.
        /// </summary>
        public static void Register()
        {
            if (Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_UPDATE") != "1")
            {
                return;
            }

            EditorApplication.update -= Run;
            EditorApplication.update += Run;
            // The tick is internal. A project reaches it through internal access, and the sample through reflection.
            EventInfo tick = typeof(EditorApplication).GetEvent("tick", BindingFlags.Static | BindingFlags.NonPublic);
            EditorApplication.CallbackFunction handler = Run;
            tick.GetRemoveMethod(true).Invoke(null, new object[] { handler });
            tick.GetAddMethod(true).Invoke(null, new object[] { handler });
        }

        private static void Run()
        {
            SampleSetup.IsUpdated();
        }
    }
}
