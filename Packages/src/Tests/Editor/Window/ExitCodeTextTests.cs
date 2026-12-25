using NUnit.Framework;
using UniMutation.Editor.Window;

namespace UniMutation.Editor.Tests.Window
{
    public class ExitCodeTextTests
    {
        /// <summary>
        /// Each exit code of the launcher has its own sentence.
        /// </summary>
        [TestCase(0, "The run finished.")]
        [TestCase(2, "Three Editor launches in a row made no progress, so the files were restored.")]
        [TestCase(3, "The launcher could not be built with this Unity.")]
        [TestCase(4, "A fatal error stopped the run, and the files were restored.")]
        [TestCase(6, "The Editor did not start the run, for example because the project does not compile, and the files were restored.")]
        [TestCase(7, "The files could not be restored; fix the cause and run restore.")]
        [TestCase(8, "An unfinished run is in the project; resume or restore it first.")]
        [TestCase(64, "The launcher rejected the arguments, or the output folder is not empty.")]
        [TestCase(130, "The run was stopped, and the files are as they were.")]
        public void Describe_KnownCodes(int code, string text)
        {
            Assert.That(ExitCodeText.Describe(code), Is.EqualTo(text));
        }

        /// <summary>
        /// A code the launcher does not use is shown as it is.
        /// </summary>
        [Test]
        public void Describe_Unknown()
        {
            Assert.That(ExitCodeText.Describe(5), Is.EqualTo("Unknown exit code 5."));
        }
    }
}
