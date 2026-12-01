using NUnit.Framework;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Session
{
    public class FatalLogTests
    {
        /// <summary>
        /// The reason follows the prefix the launcher looks for, which the launcher's EditorLog.FatalPrefix repeats.
        /// </summary>
        [Test]
        public void Line_OneLineReason_FollowsThePrefix()
        {
            Assert.That(FatalLog.Line("test assembly not found: T"), Is.EqualTo("[UniMutation] fatal: test assembly not found: T"));
        }

        /// <summary>
        /// A reason of several lines, such as the worker's diagnostics, is kept on the one line the launcher reads.
        /// </summary>
        [TestCase("a\nb", "a b")]
        [TestCase("a\r\n  b\r\n\r\nc\n", "a b c")]
        public void Line_ReasonOfSeveralLines_IsOneLine(string reason, string expected)
        {
            Assert.That(FatalLog.Line(reason), Is.EqualTo("[UniMutation] fatal: " + expected));
        }
    }
}
