using System;
using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Knows the assemblies that use a target. A test of one of them runs code of the target only by way of it, and has no reason to notice
    /// what is broken there.
    /// </summary>
    internal sealed class TargetUsers
    {
        private readonly HashSet<string> targets;
        private readonly HashSet<string> targetsAndUsers;

        /// <param name="targets">Names of the target assemblies.</param>
        /// <param name="uses">Which assembly uses which, by their names.</param>
        public TargetUsers(IReadOnlyCollection<string> targets, IEnumerable<(string User, string Used)> uses)
        {
            this.targets = new HashSet<string>(targets);
            targetsAndUsers = WithUsers(targets, uses.ToLookup(use => use.Used, use => use.User));
        }

        /// <summary>
        /// Takes what uses what from the loaded assemblies. The compiler leaves out the references that the code of an assembly does not
        /// need, so those that are there are used.
        /// </summary>
        public static TargetUsers FromLoaded(IReadOnlyCollection<string> targets)
        {
            return new TargetUsers(targets, AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => !assembly.IsDynamic)
                .Select(assembly => (assembly.GetName().Name, Used: assembly.GetReferencedAssemblies()))
                .SelectMany(assembly => assembly.Used.Select(used => (assembly.Name, used.Name))));
        }

        /// <summary>
        /// Name of the assembly that uses a target and of which a test calls more methods than of any target, or "" when there is none.
        /// </summary>
        /// <param name="calls">How many methods of each assembly the test calls.</param>
        public string MostCalledIn(IEnumerable<(string Assembly, int Methods)> calls)
        {
            // The targets come first among those that are called as much, because then nothing tells that the test is not about them.
            string most = calls
                .Where(call => targetsAndUsers.Contains(call.Assembly))
                .OrderByDescending(call => call.Methods)
                .ThenByDescending(call => targets.Contains(call.Assembly))
                .ThenBy(call => call.Assembly, StringComparer.Ordinal)
                .Select(call => call.Assembly)
                .FirstOrDefault();
            return most == null || targets.Contains(most) ? "" : most;
        }

        // Also those that use a target by way of others.
        private static HashSet<string> WithUsers(IReadOnlyCollection<string> targets, ILookup<string, string> usersByUsed)
        {
            HashSet<string> found = new HashSet<string>(targets);
            Stack<string> left = new Stack<string>(targets);
            while (left.Count > 0)
            {
                foreach (string user in usersByUsed[left.Pop()].Where(found.Add))
                {
                    left.Push(user);
                }
            }

            return found;
        }
    }
}
