namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// A source file the generation rewrote: where it is, the hash of the bytes it was generated from, and its new text.
    /// </summary>
    internal sealed class ModifiedFile
    {
        public ModifiedFile(string path, string originalSha256, string newText)
        {
            Path = path;
            OriginalSha256 = originalSha256;
            NewText = newText;
        }

        public string Path { get; }

        /// <summary>Lowercase hex SHA-256 of the original bytes, to detect edits made after the generation.</summary>
        public string OriginalSha256 { get; }

        public string NewText { get; }
    }
}
