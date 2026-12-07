using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells whether the name of a test is enough to find it.
    /// </summary>
    internal static class FixtureNames
    {
        /// <summary>
        /// Whether one of <paramref name="fixtures"/> is also the name of a type in an assembly of <paramref name="loaded"/>
        /// that is not among <paramref name="testAssemblies"/>. A run of tests by name would then run the tests of both.
        /// </summary>
        public static bool AreShared(IEnumerable<string> fixtures, IEnumerable<string> testAssemblies, IEnumerable<Assembly> loaded)
        {
            // The test framework ignores the case of assembly names too.
            HashSet<string> own = new HashSet<string>(testAssemblies, StringComparer.OrdinalIgnoreCase);
            List<Assembly> others = loaded.Where(assembly => !assembly.IsDynamic && !own.Contains(assembly.GetName().Name)).ToList();
            return fixtures.Distinct().Any(fixture => others.Any(assembly => assembly.GetType(fixture, false) != null));
        }
    }
}
