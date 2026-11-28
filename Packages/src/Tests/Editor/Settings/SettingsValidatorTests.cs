using NUnit.Framework;
using UniMutation.Editor.Settings;

namespace UniMutation.Editor.Tests.Settings
{
    public class SettingsValidatorTests
    {
        /// <summary>
        /// Settings with a target, a test assembly and known mutator types have no problem.
        /// </summary>
        [Test]
        public void Problems_ValidSettings_IsEmpty()
        {
            Assert.That(SettingsValidator.Problems(Valid()), Is.Empty);
        }

        /// <summary>
        /// A run needs a target assembly.
        /// </summary>
        [Test]
        public void Problems_NoTarget_SaysSo()
        {
            UniMutationSettings settings = Valid();
            settings.target = "";

            Assert.That(SettingsValidator.Problems(settings), Is.EqualTo(new[] { "Choose a target assembly." }));
        }

        /// <summary>
        /// A run needs at least one test assembly.
        /// </summary>
        [Test]
        public void Problems_NoTests_SaysSo()
        {
            UniMutationSettings settings = Valid();
            settings.tests = new string[0];

            Assert.That(SettingsValidator.Problems(settings), Is.EqualTo(new[] { "Choose at least one test assembly." }));
        }

        /// <summary>
        /// A run needs at least one mutator type.
        /// </summary>
        [Test]
        public void Problems_NoMutators_SaysSo()
        {
            UniMutationSettings settings = Valid();
            settings.mutators = new string[0];

            Assert.That(SettingsValidator.Problems(settings), Is.EqualTo(new[] { "Choose at least one mutator type." }));
        }

        /// <summary>
        /// A mutator type the worker does not know, as from an edited settings file, is named.
        /// </summary>
        [Test]
        public void Problems_UnknownMutator_NamesIt()
        {
            UniMutationSettings settings = Valid();
            settings.mutators = new[] { "Arithmetic", "Regex" };

            Assert.That(SettingsValidator.Problems(settings), Is.EqualTo(new[] { "Unknown mutator type 'Regex'." }));
        }

        /// <summary>
        /// Each number of the options is checked on its own: none may be negative.
        /// </summary>
        [TestCase("guardSeconds", "The guard seconds cannot be negative.")]
        [TestCase("runSeconds", "The run seconds cannot be negative.")]
        [TestCase("logLimit", "The log limit cannot be negative.")]
        [TestCase("staleSeconds", "The stale seconds cannot be negative.")]
        [TestCase("memoryLimitMb", "The memory limit cannot be negative.")]
        [TestCase("startupSeconds", "The startup seconds cannot be negative.")]
        public void Problems_NegativeNumber_SaysWhich(string field, string problem)
        {
            UniMutationSettings settings = Valid();
            SetNumber(settings, field, -1);

            Assert.That(SettingsValidator.Problems(settings), Is.EqualTo(new[] { problem }));
        }

        private static UniMutationSettings Valid()
        {
            return new UniMutationSettings
            {
                target = "Game.Core",
                tests = new[] { "Game.Core.Tests" },
                mutators = new[] { "Arithmetic", "Equality" },
            };
        }

        private static void SetNumber(UniMutationSettings settings, string field, int value)
        {
            switch (field)
            {
                case "guardSeconds":
                    settings.guardSeconds = value;
                    break;
                case "runSeconds":
                    settings.runSeconds = value;
                    break;
                case "logLimit":
                    settings.logLimit = value;
                    break;
                case "staleSeconds":
                    settings.staleSeconds = value;
                    break;
                case "memoryLimitMb":
                    settings.memoryLimitMb = value;
                    break;
                case "startupSeconds":
                    settings.startupSeconds = value;
                    break;
                default:
                    Assert.Fail("Unknown field " + field);
                    break;
            }
        }
    }
}
