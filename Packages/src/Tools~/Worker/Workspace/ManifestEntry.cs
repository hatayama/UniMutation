namespace UniMutation.Worker.Workspace
{
    /// <summary>
    /// One file the session changed: a rewritten source with its backup, or a file it created.
    /// </summary>
    internal sealed class ManifestEntry
    {
        public const string Modified = "Modified";
        public const string Created = "Created";

        /// <summary>Absolute path of the file in the project.</summary>
        public string Path { get; set; } = "";

        /// <summary><see cref="Modified"/> or <see cref="Created"/>.</summary>
        public string Kind { get; set; } = "";

        /// <summary>Absolute path of the copy of the original bytes; empty for a created file.</summary>
        public string BackupPath { get; set; } = "";

        /// <summary>Lowercase hex SHA-256 of the original bytes; empty for a created file.</summary>
        public string OriginalSha256 { get; set; } = "";

        /// <summary>Lowercase hex SHA-256 of the bytes the session wrote.</summary>
        public string MutatedSha256 { get; set; } = "";
    }
}
