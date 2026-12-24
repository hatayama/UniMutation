using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    /// <summary>
    /// Cuts down a list with this assembly, which has two fixtures, and that of NUnit, which has a test of the same name as one of them.
    /// </summary>
    public class TestTreeTests
    {
        private static readonly string OwnAssembly = typeof(TestTreeTests).Assembly.GetName().Name;
        private static readonly string A1 = NameOf(typeof(FixtureA), nameof(FixtureA.One));
        private static readonly string A2 = NameOf(typeof(FixtureA), nameof(FixtureA.Two));
        private static readonly string B1 = NameOf(typeof(FixtureB), nameof(FixtureB.One));

        /// <summary>
        /// Only the tests of the run are left, and no suite that has none of them.
        /// </summary>
        [Test]
        public void Keep_LeavesTheNamedTests()
        {
            TestTree tree = new TestTree(Listed(), new[] { OwnAssembly });

            int count = tree.Keep(new[] { A2 });

            Assert.That(count, Is.EqualTo(1));
            Assert.That(TestsIn(tree.Root), Is.EqualTo(new[] { A2 }));
            Assert.That(tree.Root.Tests.Single().Tests.Select(fixture => fixture.Name), Is.EqualTo(new[] { nameof(FixtureA) }));
        }

        /// <summary>
        /// Each run starts from the whole list again, in its order, whatever the run before has left.
        /// </summary>
        [Test]
        public void Keep_AfterAnotherRun_FindsTheOtherTests()
        {
            TestTree tree = new TestTree(Listed(), new[] { OwnAssembly });
            tree.Keep(new[] { A2 });

            int count = tree.Keep(new[] { B1, A2, A1 });

            Assert.That(count, Is.EqualTo(3));
            Assert.That(TestsIn(tree.Root), Is.EqualTo(new[] { A1, A2, B1 }));
        }

        /// <summary>
        /// Tests that share a name all run, such as the cases of a source that yields objects.
        /// </summary>
        [Test]
        public void Keep_NameOfSeveralTests_LeavesAll()
        {
            ITest root = Listed();
            ((TestSuite)root.Tests[0].Tests[0]).Add(TestOf(typeof(FixtureA), nameof(FixtureA.One)));
            TestTree tree = new TestTree(root, new[] { OwnAssembly });

            int count = tree.Keep(new[] { A1 });

            Assert.That(count, Is.EqualTo(2));
            Assert.That(TestsIn(tree.Root), Is.EqualTo(new[] { A1, A1 }));
        }

        /// <summary>
        /// The tests of an assembly that is not one of the session do not run, also when they have the name of one that does. The case of
        /// the assembly's name does not matter.
        /// </summary>
        [Test]
        public void Keep_LeavesOutOtherAssemblies()
        {
            TestTree tree = new TestTree(Listed(), new[] { OwnAssembly.ToUpperInvariant() });

            int count = tree.Keep(new[] { A1 });

            Assert.That(count, Is.EqualTo(1));
            Assert.That(tree.Root.Tests.Select(suite => suite.Name), Is.EqualTo(new[] { "Own.dll" }));
        }

        /// <summary>
        /// Names that no test has leave nothing.
        /// </summary>
        [Test]
        public void Keep_UnknownName_LeavesNothing()
        {
            TestTree tree = new TestTree(Listed(), new[] { OwnAssembly });

            int count = tree.Keep(new[] { "Unknown" });

            Assert.That(count, Is.EqualTo(0));
            Assert.That(tree.Root.Tests, Is.Empty);
        }

        /// <summary>
        /// The tests find the category that the run asks for at their assembly, next to those of the project. The root cannot have it,
        /// because the framework puts the assemblies under a new one whenever it makes a list.
        /// </summary>
        [Test]
        public void Constructor_PutsTheAssembliesIntoTheCategory()
        {
            ITest root = Listed();

            TestTree tree = new TestTree(root, new[] { OwnAssembly });
            tree.Keep(new[] { A1 });

            Assert.That(tree.Root, Is.SameAs(root));
            Assert.That(root.Properties[PropertyNames.Category], Is.Empty);
            Assert.That(root.Tests.Single().Properties[PropertyNames.Category], Is.EqualTo(new[] { "Slow", TestTree.Category }));
        }

        private static IEnumerable<string> TestsIn(ITest test)
        {
            return test.IsSuite ? test.Tests.SelectMany(TestsIn) : new[] { test.FullName };
        }

        private static ITest Listed()
        {
            TestSuite root = new TestSuite("Project");
            TestAssembly own = new TestAssembly(typeof(TestTreeTests).Assembly, "Own.dll");
            own.Properties.Add(PropertyNames.Category, "Slow");
            own.Add(SuiteOf(TestOf(typeof(FixtureA), nameof(FixtureA.One)), TestOf(typeof(FixtureA), nameof(FixtureA.Two))));
            own.Add(SuiteOf(TestOf(typeof(FixtureB), nameof(FixtureB.One))));
            TestAssembly other = new TestAssembly(typeof(TestAttribute).Assembly, "Other.dll");
            other.Add(SuiteOf(TestOf(typeof(FixtureA), nameof(FixtureA.One))));
            root.Add(own);
            root.Add(other);
            return root;
        }

        private static TestSuite SuiteOf(params TestMethod[] tests)
        {
            TestSuite suite = new TestSuite(tests[0].TypeInfo.Type.Name);
            foreach (TestMethod test in tests)
            {
                suite.Add(test);
            }

            return suite;
        }

        private static TestMethod TestOf(System.Type fixture, string method)
        {
            return new TestMethod(new MethodWrapper(fixture, method));
        }

        private static string NameOf(System.Type fixture, string method)
        {
            return fixture.FullName + "." + method;
        }

        private sealed class FixtureA
        {
            public void One()
            {
            }

            public void Two()
            {
            }
        }

        private sealed class FixtureB
        {
            public void One()
            {
            }
        }
    }
}
