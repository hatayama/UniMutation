using System;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The tests to run against one mutant.
    /// </summary>
    internal sealed class TestSelection
    {
        private TestSelection(string[] names, int count)
        {
            Names = names;
            Count = count;
        }

        /// <summary>Full names of the tests to run, or none to run all of them.</summary>
        public string[] Names { get; }

        /// <summary>
        /// Number of tests that have to run: 0 when no test can detect the mutant, and more than the names when tests share
        /// one.
        /// </summary>
        public int Count { get; }

        /// <summary>All the tests, which are <paramref name="count"/>.</summary>
        public static TestSelection All(int count)
        {
            return new TestSelection(Array.Empty<string>(), count);
        }

        /// <summary>The <paramref name="count"/> tests with the given names.</summary>
        public static TestSelection Named(string[] names, int count)
        {
            return new TestSelection(names, count);
        }
    }
}
