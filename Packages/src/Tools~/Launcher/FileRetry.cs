using System;
using System.IO;
using System.Threading;

namespace UniMutation.Launcher
{
    /// <summary>
    /// Retries file work that another process can block for a moment. On Windows a file the Editor is writing, or a
    /// folder a process that was just killed still holds, refuses access until that process lets go.
    /// </summary>
    internal static class FileRetry
    {
        /// <summary>
        /// Reads with a few quick retries, and gives the fallback when the file stays blocked.
        /// </summary>
        public static T Read<T>(Func<T> read, T fallback)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return read();
                }
                catch (Exception exception) when (IsTransient(exception))
                {
                    if (attempt >= 3)
                    {
                        return fallback;
                    }

                    Thread.Sleep(100);
                }
            }
        }

        /// <summary>
        /// Runs the action with retries a second apart, and throws the last failure when it stays blocked.
        /// </summary>
        public static void Run(Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (Exception exception) when (IsTransient(exception) && attempt < 5)
                {
                    Thread.Sleep(1000);
                }
            }
        }

        private static bool IsTransient(Exception exception)
        {
            return exception is IOException || exception is UnauthorizedAccessException;
        }
    }
}
