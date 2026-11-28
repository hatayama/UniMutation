using NUnit.Framework;
using UniMutation.Editor.Worker;

namespace UniMutation.Editor.Tests.Worker
{
    public class WorkerFailureTests
    {
        /// <summary>
        /// A failed worker command is described with its exit code and what the worker wrote to its error output, which
        /// says why, such as the target not compiling.
        /// </summary>
        [Test]
        public void Describe_WithErrorOutput_HasTheCodeAndTheError()
        {
            WorkerProcessResult result = new WorkerProcessResult(2, "", "The target sources do not compile:\nA.cs(1,1): error CS1002: ; expected\n");

            Assert.That(
                WorkerFailure.Describe("prepare", result),
                Is.EqualTo("worker prepare exited 2: The target sources do not compile:\nA.cs(1,1): error CS1002: ; expected"));
        }

        /// <summary>
        /// Without error output the description is the exit code alone.
        /// </summary>
        [Test]
        public void Describe_WithoutErrorOutput_HasTheCode()
        {
            Assert.That(WorkerFailure.Describe("prepare", new WorkerProcessResult(3, "out", "  \n")), Is.EqualTo("worker prepare exited 3"));
        }

        /// <summary>
        /// Only the first lines of a long error output are kept, so one fatal line does not carry every diagnostic.
        /// </summary>
        [Test]
        public void Describe_LongErrorOutput_KeepsTheFirstLines()
        {
            WorkerProcessResult result = new WorkerProcessResult(2, "", "1\n2\n3\n4\n5\n6\n7\n");

            Assert.That(WorkerFailure.Describe("prepare", result), Is.EqualTo("worker prepare exited 2: 1\n2\n3\n4\n5\n..."));
        }
    }
}
