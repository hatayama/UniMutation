namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// A source of the target that changed on the current branch.
    /// </summary>
    internal sealed class ChangedSource
    {
        public ChangedSource(string path, string? textBefore)
        {
            Path = path;
            TextBefore = textBefore;
        }

        public string Path { get; }

        /// <summary>What it held where the branch left the revision, or null when it is new since then.</summary>
        public string? TextBefore { get; }
    }
}
