using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Changes;

namespace UniMutation.Worker.Tests.Changes
{
    [TestClass]
    public sealed class FolderCountsTests
    {
        /// <summary>
        /// The folder with the most files comes first, and folders with the same number are in the order of their names. A file in no
        /// folder counts, too.
        /// </summary>
        [TestMethod]
        public void Of_FewFolders_CountsTheFilesOfEach()
        {
            Describe(20, "A.cs", "Assets/Z/A.cs", "Assets/Game/A.cs", "Assets/Game/B.cs", "Assets/Game/Sub/C.cs")
                .ShouldBe("Assets/Game: 2, .: 1, Assets/Game/Sub: 1, Assets/Z: 1");
        }

        /// <summary>
        /// Too many folders are put together by those that they are in.
        /// </summary>
        [TestMethod]
        public void Of_TooManyFolders_CutsThemToOneDepth()
        {
            Describe(2, "Assets/Game/A/A.cs", "Assets/Game/B/B.cs", "Assets/Game/C.cs", "Tools/X/Y/D.cs")
                .ShouldBe("Assets/Game: 3, Tools/X: 1");
        }

        /// <summary>
        /// The first folders are never put together, because nothing would be left to tell where the files are.
        /// </summary>
        [TestMethod]
        public void Of_TooManyFirstFolders_KeepsThem()
        {
            Describe(1, "A/X/A.cs", "B/B.cs").ShouldBe("A: 1, B: 1");
        }

        /// <summary>
        /// No files are in no folders.
        /// </summary>
        [TestMethod]
        public void Of_NoFiles_IsEmpty()
        {
            FolderCounts.Of(Array.Empty<string>(), 20).ShouldBeEmpty();
        }

        private static string Describe(int limit, params string[] files)
        {
            return string.Join(", ", FolderCounts.Of(files, limit).Select(folder => folder.Path + ": " + folder.Files));
        }
    }
}
