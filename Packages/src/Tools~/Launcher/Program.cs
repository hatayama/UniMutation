using System;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The launcher's entry point, which uni-mutation.sh and uni-mutation.ps1 build and run.
    /// </summary>
    internal static class Program
    {
        public static int Main(string[] args)
        {
            StopRequest stop = new StopRequest();
            using StopSignals signals = new StopSignals(stop);
            return LauncherApp.Run(args, Console.Out, Console.Error, stop);
        }
    }
}
