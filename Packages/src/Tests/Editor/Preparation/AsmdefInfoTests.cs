using NUnit.Framework;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Tests.Preparation
{
    public class AsmdefInfoTests
    {
        /// <summary>
        /// Text that is not JSON, such as an asmdef with merge conflict markers, gives no asmdef instead of an exception.
        /// </summary>
        [TestCase("{ not json")]
        [TestCase("<<<<<<< HEAD\n{ \"name\": \"A\" }\n=======\n{ \"name\": \"B\" }\n>>>>>>> other\n")]
        public void ParseOrNull_NotJson_IsNull(string text)
        {
            Assert.That(AsmdefInfo.ParseOrNull(text), Is.Null);
        }

        /// <summary>
        /// The assembly's name is the asmdef's name field.
        /// </summary>
        [Test]
        public void ParseOrNull_ReadsTheName()
        {
            Assert.That(AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Core\" }").Name, Is.EqualTo("Game.Core"));
        }

        /// <summary>
        /// A reference to either test runner assembly, by name or by its GUID, makes a test assembly.
        /// </summary>
        [TestCase("UnityEngine.TestRunner")]
        [TestCase("UnityEditor.TestRunner")]
        [TestCase("GUID:27619889b8ba8c24980f49ee34dbb44a")]
        [TestCase("GUID:0acc523941302664db1f4e527237feb3")]
        public void ParseOrNull_TestRunnerReference_IsTest(string reference)
        {
            AsmdefInfo info = AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Tests\", \"references\": [\"Game.Core\", \"" + reference + "\"] }");

            Assert.That(info.IsTest, Is.True);
        }

        /// <summary>
        /// The older way of marking a test assembly, optionalUnityReferences with TestAssemblies, makes a test assembly.
        /// </summary>
        [Test]
        public void ParseOrNull_OptionalTestAssemblies_IsTest()
        {
            AsmdefInfo info = AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Tests\", \"optionalUnityReferences\": [\"TestAssemblies\"] }");

            Assert.That(info.IsTest, Is.True);
        }

        /// <summary>
        /// A precompiled reference to NUnit makes a test assembly.
        /// </summary>
        [Test]
        public void ParseOrNull_NUnitReference_IsTest()
        {
            AsmdefInfo info = AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Tests\", \"overrideReferences\": true, \"precompiledReferences\": [\"nunit.framework.dll\"] }");

            Assert.That(info.IsTest, Is.True);
        }

        /// <summary>
        /// An assembly is only there for tests when it is not compiled without them, whichever way its definition says so.
        /// </summary>
        [TestCase("\"defineConstraints\": [\"UNITY_INCLUDE_TESTS\"]")]
        [TestCase("\"optionalUnityReferences\": [\"TestAssemblies\"]")]
        public void ParseOrNull_CompiledOnlyWithTests_IsOnlyForTests(string field)
        {
            Assert.That(AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Tests\", " + field + " }").IsOnlyForTests, Is.True);
        }

        /// <summary>
        /// A tool that uses the test runner can hold tests, but is also there for other things.
        /// </summary>
        [Test]
        public void ParseOrNull_TestRunnerReference_IsNotOnlyForTests()
        {
            AsmdefInfo info = AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Tools\", \"references\": [\"UnityEditor.TestRunner\"] }");

            Assert.That(info.IsOnlyForTests, Is.False);
        }

        /// <summary>
        /// A runtime asmdef with other references, and without the fields the test checks read, is not a test assembly.
        /// </summary>
        [Test]
        public void ParseOrNull_RuntimeAsmdef_IsNotTest()
        {
            AsmdefInfo info = AsmdefInfo.ParseOrNull("{ \"name\": \"Game.Core\", \"references\": [\"Unity.Mathematics\"] }");

            Assert.That(info.IsTest, Is.False);
        }
    }
}
