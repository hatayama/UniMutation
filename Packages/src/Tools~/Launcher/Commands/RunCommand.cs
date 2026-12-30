using System.Collections.Generic;

namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// run: mutates the target, runs its tests against every mutant under the watchdog, and writes the reports into the
    /// output folder. With --prepare-only it stops once the target is mutated, and resume runs the mutants later.
    /// </summary>
    internal static class RunCommand
    {
        public static int Execute(CommandContext context)
        {
            LauncherOptions options = context.Options;
            context.Require(options.Target, "--target");
            context.Require(options.Tests, "--tests");
            if (context.SessionExists())
            {
                return context.RefuseExistingSession();
            }

            string? earlierReport = context.EarlierReport();
            string output = context.PrepareOutput(true);
            LastRunFile.Forget(context.ProjectRoot);
            context.WaitForPid();
            List<string> arguments = context.BatchArguments();
            arguments.AddRange(new[]
            {
                "-executeMethod", CommandContext.ExecuteMethod,
                "-uniMutationTarget", options.Target!,
                "-uniMutationTests", options.Tests!,
                "-uniMutationOutput", output,
            });
            AddIfGiven(arguments, "-uniMutationGuardSeconds", options.GuardSeconds);
            AddIfGiven(arguments, "-uniMutationRunSeconds", options.RunSeconds);
            AddIfGiven(arguments, "-uniMutationLogLimit", options.LogLimit);
            AddIfGiven(arguments, "-uniMutationMutators", options.Mutators);
            AddIfGiven(arguments, "-uniMutationSince", options.Since);
            AddIfGiven(arguments, "-uniMutationOnlyMissed", earlierReport);
            AddIfGiven(arguments, "-uniMutationExclude", options.Exclude);
            AddIfGiven(arguments, "-uniMutationExcludeCode", options.ExcludeCode);
            AddIfGiven(arguments, "-uniMutationTestFilter", options.TestFilter);
            if (options.FindUselessTests)
            {
                arguments.Add("-uniMutationFindUselessTests");
            }

            WatchdogSettings settings = new WatchdogSettings(
                context.Unity,
                context.ProjectRoot,
                output,
                options.StaleSeconds,
                options.StartupSeconds,
                options.MemoryLimitMb,
                options.PrepareOnly,
                arguments);
            Watchdog watchdog = new Watchdog(settings, context.Errors, context.Stop, context.UnixSeconds);
            int code = watchdog.Run();
            return AfterWatchdog.Handle(context, code, output, watchdog.LastLog);
        }

        private static void AddIfGiven(List<string> arguments, string name, string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            arguments.Add(name);
            arguments.Add(value);
        }
    }
}
