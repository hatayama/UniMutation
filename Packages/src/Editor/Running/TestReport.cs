namespace UniMutation.Editor.Running
{
    /// <summary>
    /// What the test framework tells about a test that has ended.
    /// </summary>
    internal sealed class TestReport
    {
        /// <summary>Differs between two tests, also when they have the same name.</summary>
        public string Id { get; set; } = "";

        public string FullName { get; set; } = "";

        public double Seconds { get; set; }

        /// <summary>Neither this nor <see cref="HasFailed"/> is set for a test that was skipped or came to no result.</summary>
        public bool HasPassed { get; set; }

        public bool HasFailed { get; set; }

        public string ResultState { get; set; } = "";

        /// <summary>Can be null.</summary>
        public string Message { get; set; }

        /// <summary>Can be null.</summary>
        public string StackTrace { get; set; }
    }
}
