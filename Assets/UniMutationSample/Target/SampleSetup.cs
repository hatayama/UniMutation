namespace UniMutationSample
{
    /// <summary>
    /// Methods that only the setups of a fixture call, so the UniMutation end-to-end test sees what counts as detected when a
    /// setup fails.
    /// </summary>
    public static class SampleSetup
    {
        /// <summary>The one-time setup fails without this.</summary>
        public static bool IsOpen() => true;

        /// <summary>The setup of each test fails without this.</summary>
        public static bool IsReady() => true;
    }
}
