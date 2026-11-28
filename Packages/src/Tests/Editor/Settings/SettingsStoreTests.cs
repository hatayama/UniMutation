using System;
using System.IO;
using NUnit.Framework;
using UniMutation.Editor.Preparation;
using UniMutation.Editor.Settings;

namespace UniMutation.Editor.Tests.Settings
{
    public class SettingsStoreTests
    {
        private string projectRoot;

        [SetUp]
        public void SetUp()
        {
            projectRoot = Path.Combine(Path.GetTempPath(), "unimutation-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(projectRoot, "ProjectSettings"));
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(projectRoot, true);
        }

        /// <summary>
        /// The settings live in the project's ProjectSettings folder.
        /// </summary>
        [Test]
        public void PathFor_IsInProjectSettings()
        {
            Assert.That(SettingsStore.PathFor(projectRoot), Is.EqualTo(Path.Combine(projectRoot, "ProjectSettings", "UniMutationSettings.json")));
        }

        /// <summary>
        /// Without a saved file the window starts from the defaults: nothing chosen and the default mutator types.
        /// </summary>
        [Test]
        public void Load_NoFile_ReturnsDefaults()
        {
            UniMutationSettings settings = SettingsStore.Load(projectRoot);

            Assert.That(settings.target, Is.EqualTo(""));
            Assert.That(settings.tests, Is.Empty);
            Assert.That(settings.outputDirectory, Is.EqualTo(""));
            Assert.That(settings.guardSeconds, Is.EqualTo(0));
            Assert.That(settings.mutators, Is.EqualTo(MutatorNames.Default));
        }

        /// <summary>
        /// Every field that was saved comes back.
        /// </summary>
        [Test]
        public void Save_ThenLoad_KeepsEveryField()
        {
            UniMutationSettings saved = new UniMutationSettings
            {
                target = "Game.Core",
                tests = new[] { "Game.Core.Tests", "Game.Rules.Tests" },
                outputDirectory = "<OUTPUT_DIR>",
                guardSeconds = 3,
                runSeconds = 40,
                logLimit = 500,
                staleSeconds = 60,
                memoryLimitMb = 4096,
                startupSeconds = 900,
                mutators = new[] { "Arithmetic", "Linq" },
            };

            SettingsStore.Save(projectRoot, saved);
            UniMutationSettings loaded = SettingsStore.Load(projectRoot);

            Assert.That(loaded.target, Is.EqualTo("Game.Core"));
            Assert.That(loaded.tests, Is.EqualTo(new[] { "Game.Core.Tests", "Game.Rules.Tests" }));
            Assert.That(loaded.outputDirectory, Is.EqualTo("<OUTPUT_DIR>"));
            Assert.That(loaded.guardSeconds, Is.EqualTo(3));
            Assert.That(loaded.runSeconds, Is.EqualTo(40));
            Assert.That(loaded.logLimit, Is.EqualTo(500));
            Assert.That(loaded.staleSeconds, Is.EqualTo(60));
            Assert.That(loaded.memoryLimitMb, Is.EqualTo(4096));
            Assert.That(loaded.startupSeconds, Is.EqualTo(900));
            Assert.That(loaded.mutators, Is.EqualTo(new[] { "Arithmetic", "Linq" }));
        }

        /// <summary>
        /// A file that is not JSON is reported as unreadable settings instead of being taken for the defaults, which
        /// the next save would write over it.
        /// </summary>
        [TestCase("{ not json")]
        [TestCase("")]
        public void Load_BrokenJson_Throws(string text)
        {
            File.WriteAllText(SettingsStore.PathFor(projectRoot), text);

            Assert.Throws<SettingsLoadException>(() => SettingsStore.Load(projectRoot));
        }
    }
}
