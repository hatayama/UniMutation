using System;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public class SwitchSourceTests
    {
        /// <summary>
        /// The generated switch compiles on its own as C# 9, the language version Unity compiles user code with.
        /// </summary>
        [TestMethod]
        public void Text_CompilesAsCSharp9()
        {
            TestCompilation.Errors(SwitchSource.Text).ShouldBeEmpty();
        }

        /// <summary>
        /// Mutated code wraps property initializers in MutantContext.TrackValue, so the switch source must provide it
        /// for both static and instance properties.
        /// </summary>
        [TestMethod]
        public void Text_ProvidesMutantContextForPropertyInitializers()
        {
            const string User = @"
class C
{
    static int X { get; } = UniMutation.Generated.MutantContext.TrackValue(() => 1);
    int Y { get; } = UniMutation.Generated.MutantContext.TrackValue(() => 2);
}";

            TestCompilation.Errors(SwitchSource.Text, User).ShouldBeEmpty();
        }

        /// <summary>
        /// The switch marks the mutants the code passes only while it is given a place to mark them, so the runner sees
        /// what each test runs, and a mutant's own run pays next to nothing for it.
        /// </summary>
        [TestMethod]
        public void Is_MarksTheMutantsItIsAskedAbout_OnlyWhileRecording()
        {
            Type switchType = TestCompilation.Load(SwitchSource.Text).GetType(SwitchSource.TypeName, true)!;
            FieldInfo reached = switchType.GetField("Reached", BindingFlags.Static | BindingFlags.Public)!;
            MethodInfo isActive = switchType.GetMethod("Is", BindingFlags.Static | BindingFlags.Public)!;

            isActive.Invoke(null, new object[] { 1 }).ShouldBe(false);
            bool[] marks = new bool[3];
            reached.SetValue(null, marks);
            isActive.Invoke(null, new object[] { 2 }).ShouldBe(false);
            reached.SetValue(null, null);
            isActive.Invoke(null, new object[] { 0 }).ShouldBe(false);

            marks.ShouldBe(new[] { false, false, true });
        }

        /// <summary>
        /// The selector and guard statements that get placed in user code compile against the switch, with the
        /// selector's ID placeholder replaced by a number.
        /// </summary>
        [TestMethod]
        public void InjectedCode_CompilesAgainstTheSwitch()
        {
            string user = @"
class C
{
    int M(int a)
    {
        " + SwitchSource.EnterStatement + @"
        while (a > 0) { " + SwitchSource.LoopTickStatement + @" a--; }
        return " + SwitchSource.SelectorExpression.Replace("ID", "0") + @" ? 1 : 2;
    }
}";

            TestCompilation.Errors(SwitchSource.Text, user).ShouldBeEmpty();
        }
    }
}
