using System.IO;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Writes a source's path the way the mutants and the reports show it.
    /// </summary>
    internal static class ProjectPath
    {
        /// <summary>
        /// <paramref name="path"/> relative to <paramref name="projectRoot"/>, with '/' on every OS.
        /// </summary>
        public static string Relative(string projectRoot, string path)
        {
            return Path.GetRelativePath(projectRoot, path).Replace('\\', '/');
        }
    }
}
