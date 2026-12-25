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
    public class TestCodeTests
    {
        // What the tests below call. It stands for any method of other code.
        private const string Create = "System.Activator.CreateInstance";

        /// <summary>
        /// A test calls a method when its own code does, or a method of the tests that it calls, whatever stands between the two.
        /// </summary>
        [TestCase(nameof(Fixture.Creates))]
        [TestCase(nameof(Fixture.CreatesGenerically))]
        [TestCase(nameof(Fixture.CreatesInAHelper))]
        [TestCase(nameof(Fixture.CreatesInAGenericType))]
        [TestCase(nameof(Fixture.CreatesInAGenericMethod))]
        [TestCase(nameof(Fixture.CreatesInAConstructor))]
        [TestCase(nameof(Fixture.CreatesInALambda))]
        [TestCase(nameof(Fixture.CreatesAsynchronously))]
        [TestCase(nameof(Fixture.CreatesBetweenFrames))]
        public void CallsOf_ATestThatCalls_HasTheMethod(string name)
        {
            Assert.That(CallsOf(typeof(Fixture), name), Does.Contain(Create));
        }

        /// <summary>
        /// Methods that call each other come to an end, also when each call has other type arguments. Those of the tests are not in the result,
        /// because they are how the test calls and not what.
        /// </summary>
        [TestCase(nameof(Fixture.CallsItself))]
        [TestCase(nameof(Fixture.CallsItselfWithLargerTypes))]
        [Timeout(10000)]
        public void CallsOf_ATestThatOnlyCallsTests_IsEmpty(string name)
        {
            Assert.That(CallsOf(typeof(Fixture), name), Is.Empty);
        }

        /// <summary>
        /// A method counts once, however often the test and its setups call it.
        /// </summary>
        [Test]
        public void CallsOf_AMethodThatIsCalledTwice_HasItOnce()
        {
            Assert.That(CallsOf(typeof(FixtureWithSetUp), nameof(FixtureWithSetUp.CreatesTwice)), Is.EqualTo(new[] { Create }));
        }

        /// <summary>
        /// What a setup calls, also one of a base class, is there for the test to check.
        /// </summary>
        [TestCase(typeof(FixtureWithSetUp))]
        [TestCase(typeof(FixtureWithOneTimeSetUp))]
        [TestCase(typeof(FixtureWithSetUpInItsBase))]
        [TestCase(typeof(FixtureThatOverridesASetUp))]
        [TestCase(typeof(FixtureWithASetUpThatOverrides))]
        public void CallsOf_ASetUpThatCalls_HasTheMethod(Type fixture)
        {
            Assert.That(CallsOf(fixture, "ChecksNothing"), Is.EqualTo(new[] { Create }));
        }

        /// <summary>
        /// The attributes are read without a run of their code. An attribute can be one of the target, and the mutants in its code would
        /// count as reached by the tests.
        /// </summary>
        [Test]
        public void CallsOf_ASetUpWithAnAttributeThatCannotBeMade_HasTheMethod()
        {
            Assert.That(CallsOf(typeof(FixtureWithAThrowingAttribute), "ChecksNothing"), Is.EqualTo(new[] { Create }));
        }

        /// <summary>
        /// A teardown runs after the checks.
        /// </summary>
        [Test]
        public void CallsOf_ATearDownThatCalls_IsEmpty()
        {
            Assert.That(CallsOf(typeof(FixtureWithTearDown), "ChecksNothing"), Is.Empty);
        }

        /// <summary>
        /// Code that is not of the tests calls methods for its own ends, so only calls from the tests count.
        /// </summary>
        [Test]
        public void CallsOf_OtherCode_HasNotWhatThatCalls()
        {
            Assert.That(CallsOf(typeof(Regex), nameof(Regex.Escape)), Is.Not.Empty, "the other code no longer calls anything, so this test shows nothing");
            Assert.That(CallsOf(typeof(Fixture), nameof(Fixture.CallsOtherCode)), Is.EqualTo(new[] { "System.Text.RegularExpressions.Regex.Escape" }));
        }

        /// <summary>
        /// The code of a method cannot be read when it uses a type that is missing, or when another tool has written it in its own way. That
        /// must not stop the run.
        /// </summary>
        [Test]
        public void CallsOf_ATestThatCannotBeRead_IsEmpty()
        {
            TestCode code = new TestCode();

            Assert.That(code.CallsOf(new MethodWithBody(() => throw new TypeLoadException()), typeof(Fixture)), Is.Empty);
            Assert.That(code.CallsOf(new MethodWithBody(() => new BodyOf(0xFE, 0xFF)), typeof(Fixture)), Is.Empty);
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
        public void CallsOf_ACallBehindAnInstruction_HasTheMethod(string instruction, byte[] code)
        {
            byte[] call = BitConverter.GetBytes(typeof(Fixture).GetMethod(nameof(Fixture.Creates)).MetadataToken).Prepend((byte)0x28).ToArray();
            MethodWithBody test = new MethodWithBody(() => new BodyOf(code.Concat(call).ToArray()));

            Assert.That(NamesOf(new TestCode().CallsOf(test, typeof(Fixture))), Does.Contain(Create), instruction);
        }

        private static IReadOnlyList<string> CallsOf(Type fixture, string name)
        {
            return NamesOf(new TestCode().CallsOf(fixture.GetMethod(name), fixture));
        }

        private static IReadOnlyList<string> NamesOf(IEnumerable<MethodBase> methods)
        {
            return methods.Select(method => method.DeclaringType.FullName + "." + method.Name).ToList();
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

        private sealed class Holder
        {
            public Holder()
            {
                Held = Activator.CreateInstance<object>();
            }

            public object Held { get; }
        }

        private sealed class Fixture
        {
            public void Creates()
            {
                Activator.CreateInstance(typeof(object));
            }

            public void CreatesGenerically()
            {
                Activator.CreateInstance<object>();
            }

            public void CreatesInAHelper()
            {
                Helper();
            }

            public void CreatesInAGenericType()
            {
                Box<object>.Open();
            }

            public void CreatesInAGenericMethod()
            {
                OpenAs<object>();
            }

            public object CreatesInAConstructor()
            {
                return new Holder().Held;
            }

            public object CreatesInALambda()
            {
                Func<Type, object> create = type => Activator.CreateInstance(type);
                return create(typeof(object));
            }

            public async Task CreatesAsynchronously()
            {
                await Task.CompletedTask;
                Activator.CreateInstance<object>();
            }

            public IEnumerator CreatesBetweenFrames()
            {
                yield return null;
                Activator.CreateInstance<object>();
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
                Activator.CreateInstance<object>();
            }

            private static void OpenAs<T>() where T : class
            {
                Activator.CreateInstance<T>();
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
                Activator.CreateInstance<T>();
            }
        }

        private sealed class FixtureWithSetUp
        {
            [SetUp]
            public void SetUp()
            {
                Activator.CreateInstance<object>();
            }

            public void ChecksNothing()
            {
            }

            public void CreatesTwice()
            {
                Activator.CreateInstance<object>();
                Activator.CreateInstance<object>();
            }
        }

        private sealed class FixtureWithOneTimeSetUp
        {
            [OneTimeSetUp]
            public static void SetUp()
            {
                Activator.CreateInstance<object>();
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
                Activator.CreateInstance<object>();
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
                Activator.CreateInstance<object>();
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
                Activator.CreateInstance<object>();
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
                Activator.CreateInstance<object>();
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
                Activator.CreateInstance<object>();
            }

            public void ChecksNothing()
            {
            }
        }
    }
}
