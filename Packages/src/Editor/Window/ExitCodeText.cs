namespace UniMutation.Editor.Window
{
    /// <summary>
    /// What the launcher's exit codes mean, for the window.
    /// </summary>
    internal static class ExitCodeText
    {
        public static string Describe(int code)
        {
            switch (code)
            {
                case 0:
                    return "The run finished.";
                case 2:
                    return "Three Editor launches in a row made no progress, so the files were restored.";
                case 3:
                    return "The launcher could not be built with this Unity.";
                case 4:
                    return "A fatal error stopped the run, and the files were restored.";
                case 6:
                    return "The Editor did not start the run, for example because the project does not compile, and the files were restored.";
                case 7:
                    return "The files could not be restored; fix the cause and run restore.";
                case 8:
                    return "An unfinished run is in the project; resume or restore it first.";
                case 64:
                    return "The launcher rejected the arguments, or the output folder is not empty.";
                case 130:
                    return "The run was stopped, and the files are as they were.";
                default:
                    return "Unknown exit code " + code + ".";
            }
        }
    }
}
