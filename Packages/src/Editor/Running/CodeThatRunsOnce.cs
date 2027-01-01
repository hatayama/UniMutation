using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells which mutants need no run, because the tests that reached their code without mutants do not come to it again in this Editor.
    /// A single static field can be set from code with hundreds of them, and a run with each would only show the same again.
    /// </summary>
    internal sealed class CodeThatRunsOnce
    {
        private readonly List<(HashSet<string> Tests, bool[] Passed)> runs = new List<(HashSet<string> Tests, bool[] Passed)>();

        /// <summary>
        /// Takes in a run that did not come to the code of its mutant, and so was one of the original code.
        /// </summary>
        /// <param name="testNames">Full names of the tests that ran.</param>
        /// <param name="passed">By mutant id, whether the run came to its code.</param>
        public void Add(IEnumerable<string> testNames, bool[] passed)
        {
            runs.Add((new HashSet<string>(testNames), (bool[])passed.Clone()));
        }

        /// <summary>
        /// Whether a run has shown that the tests with these full names do not come to the code of <paramref name="mutantId"/> again.
        /// </summary>
        public bool Includes(int mutantId, IReadOnlyCollection<string> testNames)
        {
            return runs.Any(run => !run.Passed[mutantId] && testNames.All(run.Tests.Contains));
        }
    }
}
