using System.Reflection;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class FixtureNamesTests
    {
        private static readonly Assembly Own = typeof(FixtureNamesTests).Assembly;

        /// <summary>
        /// A fixture whose name is also a type of an assembly outside the run is shared, so its tests cannot be chosen by
        /// name alone.
        /// </summary>
        [Test]
        public void AreShared_TypeInAnotherAssembly_IsTrue()
        {
            bool shared = FixtureNames.AreShared(new[] { typeof(FixtureNamesTests).FullName }, new[] { "Other.Tests" }, new[] { Own });

            Assert.That(shared, Is.True);
        }

        /// <summary>
        /// A fixture that only the assemblies of the run have is not shared, whatever the case of the assembly name given.
        /// </summary>
        [Test]
        public void AreShared_TypeOnlyInTheRun_IsFalse()
        {
            string own = Own.GetName().Name.ToUpperInvariant();

            bool shared = FixtureNames.AreShared(new[] { typeof(FixtureNamesTests).FullName }, new[] { own }, new[] { Own });

            Assert.That(shared, Is.False);
        }

        /// <summary>
        /// A name that no assembly has, such as the one of a test without a type, is not shared.
        /// </summary>
        [Test]
        public void AreShared_UnknownName_IsFalse()
        {
            bool shared = FixtureNames.AreShared(new[] { "(unknown)" }, new[] { "Other.Tests" }, new[] { Own });

            Assert.That(shared, Is.False);
        }
    }
}
