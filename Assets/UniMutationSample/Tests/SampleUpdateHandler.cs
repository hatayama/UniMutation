using System;
using System.Reflection;
using System.Threading;
using UnityEditor;

namespace UniMutationSample.Tests
{
    /// <summary>
    /// Runs code of the sample all the time, whatever test is running: from the Editor's update, from its tick, and from the rest of
    /// each frame, like the objects in a scene. Only for the E2E test that sets the variable, because the other runs would give that
    /// code to tests that do not use it.
    /// </summary>
    [InitializeOnLoad]
    public static class SampleUpdateHandler
    {
        // As many as there are until the tests have run once without mutants, which is when it matters what runs.
        private static int longUpdates = 100;

        static SampleUpdateHandler()
        {
            Register();
            if (IsAskedFor())
            {
                RunInEachFrame(null);
            }
        }

        /// <summary>
        /// Adds the handlers, or moves them behind all the others when they are there already, as a project may do while the
        /// tests run.
        /// </summary>
        public static void Register()
        {
            if (!IsAskedFor())
            {
                return;
            }

            EditorApplication.update -= RunInUpdate;
            EditorApplication.update += RunInUpdate;
            // The tick is internal. A project reaches it through internal access, and the sample through reflection.
            EventInfo tick = typeof(EditorApplication).GetEvent("tick", BindingFlags.Static | BindingFlags.NonPublic);
            EditorApplication.CallbackFunction handler = Run;
            tick.GetRemoveMethod(true).Invoke(null, new object[] { handler });
            tick.GetAddMethod(true).Invoke(null, new object[] { handler });
        }

        private static bool IsAskedFor()
        {
            return Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_UPDATE") == "1";
        }

        private static void RunInUpdate()
        {
            if (longUpdates > 0)
            {
                longUpdates--;
                // Unity leaves out the rest of a frame when the frame before has only just begun.
                Thread.Sleep(50);
            }

            Run();
        }

        private static void Run()
        {
            SampleSetup.IsUpdated();
        }

        // Unity runs what is posted once, in the next frame, as it does with the rest of an async method.
        private static void RunInEachFrame(object state)
        {
            Run();
            SynchronizationContext.Current.Post(RunInEachFrame, null);
        }
    }
}
