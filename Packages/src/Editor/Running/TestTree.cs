using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The list of all tests that the framework has made, cut down to the tests of the next run. The framework otherwise makes the
    /// list again for each run and compares every test in it with every name that it is given.
    /// </summary>
    internal sealed class TestTree
    {
        /// <summary>
        /// The category that a run has to ask for. A list that the framework makes itself does not have it, so a run that did not get
        /// this one runs nothing instead of every test.
        /// </summary>
        public const string Category = "UniMutationChosen";

        // What each suite had at first. The framework keeps the suites, so each run starts from here again.
        private readonly Dictionary<ITest, ITest[]> childrenBySuite = new Dictionary<ITest, ITest[]>();

        /// <param name="root">The suite of the project, with everything in it.</param>
        /// <param name="testAssemblies">Names of the assemblies whose tests may run.</param>
        public TestTree(ITest root, IEnumerable<string> testAssemblies)
        {
            Root = root;
            HashSet<string> names = new HashSet<string>(testAssemblies, StringComparer.OrdinalIgnoreCase);
            ITest[] assemblies = root.Tests
                .Where(suite => suite is TestAssembly assembly && names.Contains(assembly.Assembly.GetName().Name))
                .ToArray();
            childrenBySuite.Add(root, assemblies);
            foreach (ITest assembly in assemblies)
            {
                // Not the root, because the framework puts the assemblies under a new one whenever it makes a list.
                assembly.Properties.Add(PropertyNames.Category, Category);
                Remember(assembly);
            }
        }

        /// <summary>The suite of the project, with only the tests of the last <see cref="Keep"/>.</summary>
        public ITest Root { get; }

        /// <summary>
        /// Leaves only the tests with one of <paramref name="names"/>, and the suites that they are in.
        /// </summary>
        /// <returns>How many tests are left. Several can share a name.</returns>
        public int Keep(IEnumerable<string> names)
        {
            return KeepIn(Root, new HashSet<string>(names));
        }

        private int KeepIn(ITest test, HashSet<string> names)
        {
            if (!test.IsSuite)
            {
                return names.Contains(test.FullName) ? 1 : 0;
            }

            test.Tests.Clear();
            int count = 0;
            foreach (ITest child in childrenBySuite[test])
            {
                int kept = KeepIn(child, names);
                if (kept > 0)
                {
                    test.Tests.Add(child);
                }

                count += kept;
            }

            return count;
        }

        private void Remember(ITest suite)
        {
            childrenBySuite.Add(suite, suite.Tests.ToArray());
            foreach (ITest child in suite.Tests.Where(test => test.IsSuite))
            {
                Remember(child);
            }
        }
    }
}
