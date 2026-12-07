namespace UniMutationSample
{
    /// <summary>
    /// Methods that only setups call, so the UniMutation end-to-end test sees what counts as detected when a
    /// setup fails.
    /// </summary>
    public static class SampleSetup
    {
        /// <summary>The one-time setup fails without this.</summary>
        public static bool IsOpen() => true;

        /// <summary>The setup of each test fails without this.</summary>
        public static bool IsReady() => true;

        /// <summary>The setup that the fixtures of a namespace share fails without this.</summary>
        public static bool IsStarted() => true;
    }
}
