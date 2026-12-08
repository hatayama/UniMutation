using System;
using UnityEditor;

namespace UniMutationSample.Tests
{
    /// <summary>
    /// Runs code of the sample all the time, whatever test is running. Only for the E2E test that sets the variable, because the
    /// other runs would give that code to tests that do not use it.
    /// </summary>
    [InitializeOnLoad]
    public static class SampleUpdateHandler
    {
        static SampleUpdateHandler()
        {
            if (Environment.GetEnvironmentVariable("UNIMUTATION_SAMPLE_UPDATE") == "1")
            {
                EditorApplication.update += () => SampleSetup.IsUpdated();
            }
        }
    }
}
