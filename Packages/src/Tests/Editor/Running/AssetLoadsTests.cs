using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class AssetLoadsTests
    {
        /// <summary>
        /// A test loads an asset when its own code does, or a method of the tests that it calls, whatever stands between the two.
        /// </summary>
        [TestCase(nameof(Fixture.Loads))]
        [TestCase(nameof(Fixture.LoadsGenerically))]
        [TestCase(nameof(Fixture.LoadsInAHelper))]
        [TestCase(nameof(Fixture.LoadsInAGenericType))]
        [TestCase(nameof(Fixture.LoadsInAGenericMethod))]
        [TestCase(nameof(Fixture.LoadsInAConstructor))]
        [TestCase(nameof(Fixture.LoadsInALambda))]
        [TestCase(nameof(Fixture.LoadsAsynchronously))]
        [TestCase(nameof(Fixture.LoadsBetweenFrames))]
        public void IsDoneBy_ATestThatLoads_IsTrue(string name)
        {
            Assert.That(IsDoneBy(typeof(Fixture), name), Is.True);
        }

        /// <summary>
        /// Other methods of the same type do not load anything, and methods that call each other come to an end, also when each call has
        /// other type arguments.
        /// </summary>
        [TestCase(nameof(Fixture.Saves))]
        [TestCase(nameof(Fixture.CallsItself))]
        [TestCase(nameof(Fixture.CallsItselfWithLargerTypes))]
        [Timeout(10000)]
        public void IsDoneBy_ATestThatDoesNot_IsFalse(string name)
        {
            Assert.That(IsDoneBy(typeof(Fixture), name), Is.False);
        }

        /// <summary>
        /// What a setup loads, also one of a base class, is there for the test to check.
        /// </summary>
        [TestCase(typeof(FixtureWithSetUp))]
        [TestCase(typeof(FixtureWithOneTimeSetUp))]
        [TestCase(typeof(FixtureWithSetUpInItsBase))]
        [TestCase(typeof(FixtureThatOverridesASetUp))]
        [TestCase(typeof(FixtureWithASetUpThatOverrides))]
        public void IsDoneBy_ASetUpThatLoads_IsTrue(Type fixture)
        {
            Assert.That(IsDoneBy(fixture, "ChecksNothing"), Is.True);
        }

        /// <summary>
        /// The attributes are read without a run of their code. An attribute can be one of the target, and the mutants in its code would
        /// count as reached by the tests.
        /// </summary>
        [Test]
        public void IsDoneBy_ASetUpWithAnAttributeThatCannotBeMade_IsTrue()
        {
            Assert.That(IsDoneBy(typeof(FixtureWithAThrowingAttribute), "ChecksNothing"), Is.True);
        }

        /// <summary>
        /// A teardown runs after the checks.
        /// </summary>
        [Test]
        public void IsDoneBy_ATearDownThatLoads_IsFalse()
        {
            Assert.That(IsDoneBy(typeof(FixtureWithTearDown), "ChecksNothing"), Is.False);
        }

        /// <summary>
        /// Code that is not of the tests can load assets for its own ends, so only calls from the tests count.
        /// </summary>
        [Test]
        public void IsDoneBy_OtherCodeThatLoads_IsFalse()
        {
            AssetLoads loads = new AssetLoads(new[] { "System.Text.RegularExpressions.RegexParser.Escape" });
            MethodInfo other = typeof(Regex).GetMethod(nameof(Regex.Escape));
            MethodInfo test = typeof(Fixture).GetMethod(nameof(Fixture.CallsOtherCode));

            Assert.That(loads.IsDoneBy(other, typeof(Regex)), Is.True, "the other code no longer makes the call that this test is about");
            Assert.That(loads.IsDoneBy(test, typeof(Fixture)), Is.False);
        }

        /// <summary>
        /// The code of a method cannot be read when it uses a type that is missing, or when another tool has written it in its own way. That
        /// must not stop the run.
        /// </summary>
        [Test]
        public void IsDoneBy_ATestThatCannotBeRead_IsFalse()
        {
            AssetLoads loads = new AssetLoads(new[] { "Any" });

            Assert.That(loads.IsDoneBy(new MethodWithBody(() => throw new TypeLoadException()), typeof(Fixture)), Is.False);
            Assert.That(loads.IsDoneBy(new MethodWithBody(() => new BodyOf(0xFE, 0xFF)), typeof(Fixture)), Is.False);
        }

        /// <summary>
        /// The call behind an instruction is only found when the operand of the instruction is skipped in its size. The operands here read
        /// as the start of other calls. A call of a method that is missing hides none of the others.
        /// </summary>
        [TestCase("nop", new byte[] { 0x00 })]
        [TestCase("br.s", new byte[] { 0x2B, 0x28 })]
        [TestCase("ldc.i4.s", new byte[] { 0x1F, 0x28 })]
        [TestCase("ldloc.s", new byte[] { 0x11, 0x28 })]
        [TestCase("ldloc", new byte[] { 0xFE, 0x0C, 0x28, 0x28 })]
        [TestCase("ldc.i4", new byte[] { 0x20, 0x28, 0x28, 0x28, 0x28 })]
        [TestCase("ldc.i8", new byte[] { 0x21, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28 })]
        [TestCase("ldc.r4", new byte[] { 0x22, 0x28, 0x28, 0x28, 0x28 })]
        [TestCase("ldc.r8", new byte[] { 0x23, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28 })]
        [TestCase("call", new byte[] { 0x28, 0xFF, 0xFF, 0xFF, 0x0A })]
        [TestCase("switch", new byte[] { 0x45, 0x02, 0x00, 0x00, 0x00, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28, 0x28 })]
        public void IsDoneBy_ACallBehindAnInstruction_IsTrue(string instruction, byte[] code)
        {
            byte[] call = BitConverter.GetBytes(typeof(Database).GetMethod(nameof(Database.LoadAt)).MetadataToken).Prepend((byte)0x28).ToArray();
            MethodWithBody test = new MethodWithBody(() => new BodyOf(code.Concat(call).ToArray()));

            Assert.That(LoadsOfDatabase().IsDoneBy(test, typeof(Fixture)), Is.True, instruction);
        }

        private static bool IsDoneBy(Type fixture, string name)
        {
            return LoadsOfDatabase().IsDoneBy(fixture.GetMethod(name), fixture);
        }

        private static AssetLoads LoadsOfDatabase()
        {
            return new AssetLoads(new[] { typeof(Database).FullName + ".Load" });
        }

        private sealed class BodyOf : MethodBody
        {
            private readonly byte[] code;

            public BodyOf(params byte[] code)
            {
                this.code = code;
            }

            public override byte[] GetILAsByteArray()
            {
                return code;
            }
        }

        // A method of this assembly with any code.
        private sealed class MethodWithBody : MethodInfo
        {
            private readonly Func<MethodBody> readBody;

            public MethodWithBody(Func<MethodBody> readBody)
            {
                this.readBody = readBody;
            }

            public override ICustomAttributeProvider ReturnTypeCustomAttributes => throw new NotSupportedException();

            public override MethodAttributes Attributes => MethodAttributes.Public;

            public override RuntimeMethodHandle MethodHandle => throw new NotSupportedException();

            public override Type DeclaringType => typeof(Fixture);

            public override string Name => "WithBody";

            public override Module Module => typeof(Fixture).Module;

            public override Type ReflectedType => typeof(Fixture);

            public override MethodBody GetMethodBody()
            {
                return readBody();
            }

            public override MethodInfo GetBaseDefinition()
            {
                return this;
            }

            public override object[] GetCustomAttributes(bool inherit)
            {
                return Array.Empty<Attribute>();
            }

            public override object[] GetCustomAttributes(Type attributeType, bool inherit)
            {
                return Array.Empty<Attribute>();
            }

            public override MethodImplAttributes GetMethodImplementationFlags()
            {
                return MethodImplAttributes.IL;
            }

            public override ParameterInfo[] GetParameters()
            {
                return Array.Empty<ParameterInfo>();
            }

            public override object Invoke(object target, BindingFlags flags, Binder binder, object[] parameters, CultureInfo culture)
            {
                throw new NotSupportedException();
            }

            public override bool IsDefined(Type attributeType, bool inherit)
            {
                return false;
            }
        }

        private static class Database
        {
            public static object LoadAt(string path)
            {
                return path;
            }

            public static T LoadAs<T>(string path) where T : class
            {
                return path as T;
            }

            public static void Save()
            {
            }
        }

        private sealed class Loaded
        {
            public Loaded()
            {
                Asset = Database.LoadAt("a");
            }

            public object Asset { get; }
        }

        private sealed class Fixture
        {
            public void Loads()
            {
                Database.LoadAt("a");
            }

            public void LoadsGenerically()
            {
                Database.LoadAs<string>("a");
            }

            public void LoadsInAHelper()
            {
                Helper();
            }

            public void LoadsInAGenericType()
            {
                Box<string>.Open();
            }

            public void LoadsInAGenericMethod()
            {
                OpenAs<string>();
            }

            public object LoadsInAConstructor()
            {
                return new Loaded().Asset;
            }

            public object LoadsInALambda()
            {
                Func<string, object> load = path => Database.LoadAt(path);
                return load("a");
            }

            public async Task LoadsAsynchronously()
            {
                await Task.CompletedTask;
                Database.LoadAt("a");
            }

            public IEnumerator LoadsBetweenFrames()
            {
                yield return null;
                Database.LoadAt("a");
            }

            public void Saves()
            {
                Database.Save();
            }

            public void CallsItself()
            {
                CallsItself();
            }

            public void CallsItselfWithLargerTypes()
            {
                Grow<int>(3);
                Growing<int>.Grow(3);
            }

            private static void Grow<T>(int left)
            {
                if (left > 0)
                {
                    Grow<List<T>>(left - 1);
                }
            }

            public string CallsOtherCode(string value)
            {
                return Regex.Escape(value);
            }

            private static void Helper()
            {
                Database.LoadAt("a");
            }

            private static void OpenAs<T>() where T : class
            {
                Database.LoadAs<T>("a");
            }
        }

        private static class Growing<T>
        {
            public static void Grow(int left)
            {
                if (left > 0)
                {
                    Growing<List<T>>.Grow(left - 1);
                }
            }
        }

        private static class Box<T> where T : class
        {
            public static void Open()
            {
                Database.LoadAs<T>("a");
            }
        }

        private sealed class FixtureWithSetUp
        {
            [SetUp]
            public void SetUp()
            {
                Database.LoadAt("a");
            }

            public void ChecksNothing()
            {
            }
        }

        private sealed class FixtureWithOneTimeSetUp
        {
            [OneTimeSetUp]
            public static void SetUp()
            {
                Database.LoadAt("a");
            }

            public void ChecksNothing()
            {
            }
        }

        private class BaseWithSetUp
        {
            [SetUp]
            protected void SetUp()
            {
                Database.LoadAt("a");
            }
        }

        private sealed class FixtureWithSetUpInItsBase : BaseWithSetUp
        {
            public void ChecksNothing()
            {
            }
        }

        private class BaseWithEmptySetUp
        {
            [SetUp]
            protected virtual void SetUp()
            {
            }
        }

        private sealed class FixtureThatOverridesASetUp : BaseWithEmptySetUp
        {
            public void ChecksNothing()
            {
            }

            protected override void SetUp()
            {
                Database.LoadAt("a");
            }
        }

        private class BaseWithAPlainMethod
        {
            protected virtual void Prepare()
            {
            }
        }

        private sealed class FixtureWithASetUpThatOverrides : BaseWithAPlainMethod
        {
            public void ChecksNothing()
            {
            }

            [SetUp]
            protected override void Prepare()
            {
                Database.LoadAt("a");
            }
        }

        private sealed class ThrowingAttribute : Attribute
        {
            public ThrowingAttribute()
            {
                throw new InvalidOperationException();
            }
        }

        private sealed class FixtureWithAThrowingAttribute
        {
            [SetUp]
            [Throwing]
            public void SetUp()
            {
                Database.LoadAt("a");
            }

            public void ChecksNothing()
            {
            }
        }

        private sealed class FixtureWithTearDown
        {
            [TearDown]
            public void TearDown()
            {
                Database.LoadAt("a");
            }

            public void ChecksNothing()
            {
            }
        }
    }
}
