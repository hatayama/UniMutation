using System;
using System.IO;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Moves a folder, also onto another volume, where a plain move is refused.
    /// </summary>
    internal static class DirectoryMover
    {
        public static void Move(string from, string to)
        {
            if (!string.Equals(Path.GetPathRoot(from), Path.GetPathRoot(to), StringComparison.OrdinalIgnoreCase))
            {
                CopyThenDelete(from, to);
                return;
            }

            try
            {
                FileRetry.Run(() => Directory.Move(from, to));
            }
            catch (IOException)
            {
                // On Unix every path has the root "/", so another volume shows only as a failed rename.
                CopyThenDelete(from, to);
            }
        }

        /// <summary>
        /// Copies every file and folder under from into to, then deletes from.
        /// </summary>
        internal static void CopyThenDelete(string from, string to)
        {
            Copy(new DirectoryInfo(from), to);
            FileRetry.Run(() => Directory.Delete(from, true));
        }

        private static void Copy(DirectoryInfo from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (FileInfo file in from.GetFiles())
            {
                file.CopyTo(Path.Combine(to, file.Name), true);
            }

            foreach (DirectoryInfo folder in from.GetDirectories())
            {
                Copy(folder, Path.Combine(to, folder.Name));
            }
        }
    }
}
