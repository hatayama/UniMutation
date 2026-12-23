using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Tests.Preparation
{
    public class ResponseFileOptionsTests
    {
        private string projectRoot;
        private string asmdefDirectory;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(Path.GetTempPath(), "UniMutationResponseFile-" + Guid.NewGuid().ToString("N"));
            asmdefDirectory = Path.Combine(projectRoot, "Assets", "Game");
            Directory.CreateDirectory(asmdefDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(projectRoot, true);
        }

        /// <summary>
        /// The csc.rsp beside the asmdef is the one Unity compiles the assembly with, also when Assets has one.
        /// </summary>
        [Test]
        public void Read_ResponseFileBesideTheAsmdef_WinsOverTheOneOfAssets()
        {
            Write(Path.Combine(projectRoot, "Assets", "csc.rsp"), "-langversion:10");
            Write(Path.Combine(asmdefDirectory, "csc.rsp"), "-langversion:preview");

            Assert.That(ResponseFileOptions.Read(projectRoot, asmdefDirectory).LanguageVersion, Is.EqualTo("preview"));
        }

        /// <summary>
        /// Without a csc.rsp beside the asmdef, Unity compiles the assembly with the csc.rsp of Assets.
        /// </summary>
        [Test]
        public void Read_NoResponseFileBesideTheAsmdef_TakesTheOneOfAssets()
        {
            Write(Path.Combine(projectRoot, "Assets", "csc.rsp"), "-langversion:10");

            Assert.That(ResponseFileOptions.Read(projectRoot, asmdefDirectory).LanguageVersion, Is.EqualTo("10"));
        }

        /// <summary>
        /// Without any csc.rsp, Unity still reads the response file of Assets by its old name.
        /// </summary>
        [Test]
        public void Read_OnlyTheOldNameInAssets_TakesIt()
        {
            Write(Path.Combine(projectRoot, "Assets", "mcs.rsp"), "-langversion:10");

            Assert.That(ResponseFileOptions.Read(projectRoot, asmdefDirectory).LanguageVersion, Is.EqualTo("10"));
        }

        /// <summary>
        /// Without a response file, nothing is set: no language version, no unsafe code and no analyzers.
        /// </summary>
        [Test]
        public void Read_NoResponseFile_SetsNothing()
        {
            ResponseFileOptions options = ResponseFileOptions.Read(projectRoot, asmdefDirectory);

            Assert.That(options.LanguageVersion, Is.EqualTo(""));
            Assert.That(options.AllowUnsafeCode, Is.False);
            Assert.That(options.Analyzers, Is.Empty);
            Assert.That(options.AdditionalFiles, Is.Empty);
        }

        /// <summary>
        /// The compiler takes the last language version it is given, written with - or /, and the response file can allow
        /// unsafe code, as projects did before asmdefs had the option.
        /// </summary>
        [Test]
        public void Read_SeveralLanguageVersionsAndUnsafe_TakesTheLastAndAllowsUnsafe()
        {
            Write(Path.Combine(asmdefDirectory, "csc.rsp"), "-nowarn:1998\n-langversion:9.0\n/langversion:latest\n-unsafe\n-nullable:enable");

            ResponseFileOptions options = ResponseFileOptions.Read(projectRoot, asmdefDirectory);

            Assert.That(options.LanguageVersion, Is.EqualTo("latest"));
            Assert.That(options.AllowUnsafeCode, Is.True);
        }

        /// <summary>
        /// The analyzers and additional files that the response file names are found from the project folder, where Unity
        /// runs the compiler. One option can name several, in quotes or not.
        /// </summary>
        [Test]
        public void Read_AnalyzersAndAdditionalFiles_AreAbsolutePathsInTheProject()
        {
            Write(
                Path.Combine(asmdefDirectory, "csc.rsp"),
                "-analyzer:Assets/Analyzers/One.dll\n-a:\"Assets/My Analyzers/Two.dll\"\n-additionalfile:\"Settings/A.txt\"\n-additionalfile:Settings/B.txt;Settings/C.txt");

            ResponseFileOptions options = ResponseFileOptions.Read(projectRoot, asmdefDirectory);

            Assert.That(options.Analyzers, Is.EqualTo(new[]
            {
                InProject("Assets", "Analyzers", "One.dll"), InProject("Assets", "My Analyzers", "Two.dll"),
            }));
            Assert.That(options.AdditionalFiles, Is.EqualTo(new[]
            {
                InProject("Settings", "A.txt"), InProject("Settings", "B.txt"), InProject("Settings", "C.txt"),
            }));
        }

        private string InProject(params string[] names)
        {
            return Path.GetFullPath(Path.Combine(projectRoot, Path.Combine(names)));
        }

        private static void Write(string path, string text)
        {
            File.WriteAllText(path, text);
        }
    }
}
