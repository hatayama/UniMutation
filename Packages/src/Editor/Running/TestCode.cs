using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells from the compiled code of the tests what other code each of them calls.
    /// </summary>
    internal sealed class TestCode
    {
        private const string TestLibrary = "nunit.framework";

        private static readonly string[] SetUps =
        {
            "SetUpAttribute", "OneTimeSetUpAttribute", "UnitySetUpAttribute", "UnityOneTimeSetUpAttribute",
        };

        private readonly Dictionary<MethodBase, IReadOnlyList<MethodBase>> called = new Dictionary<MethodBase, IReadOnlyList<MethodBase>>();
        private readonly Dictionary<Assembly, bool> areTests = new Dictionary<Assembly, bool>();

        /// <summary>
        /// The methods of other code that <paramref name="test"/> and the setups of its <paramref name="fixture"/> call, each of them once.
        /// What they call by way of other methods in the code of the tests counts, too.
        /// </summary>
        public IReadOnlyCollection<MethodBase> CallsOf(MethodInfo test, Type fixture)
        {
            HashSet<MethodBase> seen = new HashSet<MethodBase>(SetUpsOf(fixture).Prepend(test));
            Stack<MethodBase> left = new Stack<MethodBase>(seen);
            List<MethodBase> others = new List<MethodBase>();
            while (left.Count > 0)
            {
                foreach (MethodBase method in CalledBy(left.Pop()).Where(seen.Add))
                {
                    if (IsOfTests(method.Module.Assembly))
                    {
                        left.Push(method);
                    }
                    else
                    {
                        others.Add(method);
                    }
                }
            }

            return others;
        }

        private static IEnumerable<MethodInfo> SetUpsOf(Type fixture)
        {
            return fixture
                .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(method => CompiledCode.HasAttribute(method, SetUps));
        }

        private IReadOnlyList<MethodBase> CalledBy(MethodBase method)
        {
            if (!called.TryGetValue(method, out IReadOnlyList<MethodBase> methods))
            {
                methods = CompiledCode.CalledBy(method);
                called.Add(method, methods);
            }

            return methods;
        }

        // Test code has checks, also when it is in an assembly of helpers.
        private bool IsOfTests(Assembly assembly)
        {
            if (!areTests.TryGetValue(assembly, out bool isOfTests))
            {
                isOfTests = assembly.GetReferencedAssemblies().Any(reference => reference.Name == TestLibrary);
                areTests.Add(assembly, isOfTests);
            }

            return isOfTests;
        }
    }
}
