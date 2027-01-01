namespace UniMutation.Launcher
{
    /// <summary>
    /// The launcher's exit codes. The entry scripts add 3 for a launcher they could not build.
    /// </summary>
    internal static class ExitCodes
    {
        /// <summary>
        /// Finished; also prepared with --prepare-only, ready for check, and nothing to restore.
        /// </summary>
        public const int Done = 0;

        /// <summary>
        /// Three launches in a row made no progress; the project's files were restored.
        /// </summary>
        public const int NoProgress = 2;

        /// <summary>
        /// A fatal error stopped the session, the dry run failed, or the Editor rejected an option; the files were restored.
        /// </summary>
        public const int Fatal = 4;

        /// <summary>
        /// The Editor did not start the runner; the project's files were restored.
        /// </summary>
        public const int NotStarted = 6;

        /// <summary>
        /// The project's files could not be restored; the session is kept, and restore retries.
        /// </summary>
        public const int NotRestored = 7;

        /// <summary>
        /// run or check found a session that is already there, or resume found none.
        /// </summary>
        public const int SessionConflict = 8;

        /// <summary>
        /// Wrong arguments, an output folder that is not empty, or a project that asks for another version of the package.
        /// </summary>
        public const int Usage = 64;

        /// <summary>
        /// The run or the dry run was stopped from outside. When the project's files were mutated already, they still are, and the session is
        /// kept. It is what a shell reports for a command that Ctrl+C has ended.
        /// </summary>
        public const int Stopped = 130;
    }
}
