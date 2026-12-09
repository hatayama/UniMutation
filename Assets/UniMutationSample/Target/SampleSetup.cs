namespace UniMutationSample
{
    /// <summary>
    /// Methods that run around the tests, so the UniMutation end-to-end test sees what counts as detected when a setup fails,
    /// and which code belongs to no test.
    /// </summary>
    public static class SampleSetup
    {
        /// <summary>The one-time setup fails without this.</summary>
        public static bool IsOpen() => true;

        /// <summary>The setup of each test fails without this.</summary>
        public static bool IsReady() => true;

        /// <summary>The setup that the fixtures of a namespace share fails without this.</summary>
        public static bool IsStarted() => true;

        /// <summary>No test calls this. Handlers of the Editor's update and tick do when an E2E test asks for them.</summary>
        public static bool IsUpdated() => true;
    }
}
