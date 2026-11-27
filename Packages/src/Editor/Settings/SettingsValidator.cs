using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Settings
{
    /// <summary>
    /// Says what keeps settings from starting a run.
    /// </summary>
    internal static class SettingsValidator
    {
        /// <summary>
        /// One sentence for each problem; empty when the settings can start a run.
        /// </summary>
        public static IReadOnlyList<string> Problems(UniMutationSettings settings)
        {
            List<string> problems = new List<string>();
            if (settings.target.Length == 0)
            {
                problems.Add("Choose a target assembly.");
            }

            if (settings.tests.Length == 0)
            {
                problems.Add("Choose at least one test assembly.");
            }

            if (settings.mutators.Length == 0)
            {
                problems.Add("Choose at least one mutator type.");
            }

            problems.AddRange(settings.mutators
                .Where(name => !MutatorNames.All.Contains(name))
                .Select(name => "Unknown mutator type '" + name + "'."));
            AddIfNegative(problems, settings.guardSeconds, "guard seconds");
            AddIfNegative(problems, settings.runSeconds, "run seconds");
            AddIfNegative(problems, settings.logLimit, "log limit");
            AddIfNegative(problems, settings.staleSeconds, "stale seconds");
            AddIfNegative(problems, settings.memoryLimitMb, "memory limit");
            AddIfNegative(problems, settings.startupSeconds, "startup seconds");
            return problems;
        }

        // 0 leaves the default, so only a negative number is wrong here; the Editor and the launcher check the rest.
        private static void AddIfNegative(List<string> problems, int value, string name)
        {
            if (value < 0)
            {
                problems.Add("The " + name + " cannot be negative.");
            }
        }
    }
}
