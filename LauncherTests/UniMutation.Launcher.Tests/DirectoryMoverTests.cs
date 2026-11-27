using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace UniMutation.Launcher.Tests
{
    [TestClass]
    public sealed class DirectoryMoverTests
    {
        /// <summary>
        /// The copy used for a move onto another volume takes every nested file and folder and removes the source.
        /// </summary>
        [TestMethod]
        public void DirectoryMover_CopyThenDelete_MovesNestedFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), "unimutation-launcher-tests", Guid.NewGuid().ToString("N"));
            try
            {
                string from = Path.Combine(root, "from");
                string to = Path.Combine(root, "to");
                Directory.CreateDirectory(Path.Combine(from, "backup", "Assets"));
                File.WriteAllText(Path.Combine(from, "state.json"), "{}");
                File.WriteAllText(Path.Combine(from, "backup", "Assets", "A.cs"), "class A { }");

                DirectoryMover.CopyThenDelete(from, to);

                Directory.Exists(from).ShouldBeFalse();
                File.ReadAllText(Path.Combine(to, "state.json")).ShouldBe("{}");
                File.ReadAllText(Path.Combine(to, "backup", "Assets", "A.cs")).ShouldBe("class A { }");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }
    }
}
