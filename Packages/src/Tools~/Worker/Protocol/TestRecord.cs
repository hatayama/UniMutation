namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// One test the run knows about.
    /// </summary>
    internal sealed class TestRecord
    {
        public string FullName { get; set; } = "";

        /// <summary>Full name of the test class.</summary>
        public string Fixture { get; set; } = "";
    }
}
