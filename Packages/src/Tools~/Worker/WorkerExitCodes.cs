namespace UniMutation.Worker
{
    /// <summary>
    /// Process exit codes of the worker. The editor and the shell entry point branch on these values.
    /// </summary>
    internal static class WorkerExitCodes
    {
        public const int Success = 0;
        public const int OriginalDoesNotCompile = 2;
        public const int ManifestExists = 3;
        public const int InvalidInput = 4;
        public const int RestoreConflict = 5;
        public const int NoMutants = 6;
        public const int EditorGone = 7;
        public const int Usage = 64;
    }
}
