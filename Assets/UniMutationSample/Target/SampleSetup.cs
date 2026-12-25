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

        /// <summary>No test calls this or the ones below. The Editor does when an E2E test asks for it, this one in every update.</summary>
        public static bool IsUpdated() => true;

        /// <summary>In an update about once a second.</summary>
        public static bool IsUpdatedNowAndThen() => true;

        /// <summary>In every tick.</summary>
        public static bool IsTicked() => true;

        /// <summary>In every frame, after the updates.</summary>
        public static bool IsPosted() => true;
    }
}
