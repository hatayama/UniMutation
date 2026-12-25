namespace UniMutation.Launcher
{
    /// <summary>
    /// Tells how an Editor ended from its exit code.
    /// </summary>
    internal static class EditorExit
    {
        /// <summary>
        /// Whether the Editor crashed. A process that a signal ended has 128 plus the signal's number as its code, and one that an exception
        /// ended on Windows a negative one. The codes above are Unity's own, such as 198 for a missing license.
        /// </summary>
        public static bool IsCrash(int code)
        {
            return code < 0 || (code > 128 && code < 160);
        }
    }
}
