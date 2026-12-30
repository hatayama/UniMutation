using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public sealed class ExcludedCodeTests
    {
        /// <summary>
        /// What is mutated, here the part in « », is left out when the statement it is in matches, wherever it is in that statement.
        /// A member without statements counts with its expression, and a field with the whole declaration.
        /// </summary>
        [TestMethod]
        [DataRow(@"^Log\.", "void M() { Log.Info(«\"a\"»); }")]
        [DataRow(@"^Log\.", "void M() { «Log.Info(\"a\");» }")]
        [DataRow(@"^Log\.", "void M() { /* why */ Log\n.Info(\"a\" + // more\n «b»); }")]
        [DataRow(@"^Log\.Info\(""a"" \+ b\);$", "void M() { Log.Info(\"a\"   +\n   «b»); }")]
        [DataRow(@"^Log\.Info\(a, b\);$", "void M() { Log.Info(\n    a,\n    «b»\n); }")]
        [DataRow(@"^Log\.", "void M() => Log.Info(«\"a\"»);")]
        [DataRow(@"^Log\.", "int P { get { Log.Info(«\"a\"»); return 1; } }")]
        [DataRow(@"^if \(Log\.Enabled\)$", "void M() { if («Log.Enabled») { Run(); } }")]
        [DataRow(@"^Log\.", "void M() { Run(() => { Log.Info(«\"a\"»); }); }")]
        [DataRow(@"string label = ", "string label = «\"a\"»;")]
        [DataRow(@"base\(", "A(int a) : base(«a + 1») { Run(); }")]
        public void Holds_StatementMatches_IsTrue(string expression, string member)
        {
            new ExcludedCode(expression).Holds(Marked(member)).ShouldBeTrue();
        }

        /// <summary>
        /// Other statements do not count: neither those around the statement nor those inside it, and neither does a comment.
        /// </summary>
        [TestMethod]
        [DataRow(@"Log\.", "void M() { Run(«\"a\"»); Log.Info(\"b\"); }")]
        [DataRow(@"Log\.", "void M() { if («a > 1») { Log.Info(\"b\"); } }")]
        [DataRow(@"Log\.", "void M() { for (int i = 0; «i < 3»; i++) Log.Info(\"b\"); }")]
        [DataRow(@"Log\.", "void M() { while (Log.Enabled) { Run(«\"a\"»); } }")]
        [DataRow(@"Log\.", "void M() { Run(«\"a\"» /* Log.Info */); }")]
        [DataRow(@"Log\.", "void M() { «Run(() => { Log.Info(\"b\"); });» }")]
        [DataRow(@"^M", "void M() { Run(«\"a\"»); }")]
        [DataRow(@"log\.", "void M() { Log.Info(«\"a\"»); }")]
        public void Holds_OnlyOtherCodeMatches_IsFalse(string expression, string member)
        {
            new ExcludedCode(expression).Holds(Marked(member)).ShouldBeFalse();
        }

        /// <summary>
        /// A block that is emptied is left out only when every statement in it matches, since the others would go untested.
        /// </summary>
        [TestMethod]
        [DataRow("void M() «{ Log.Info(\"a\"); Log.Info(\"b\"); }»", true)]
        [DataRow("void M() «{ Log.Info(\"a\"); { Log.Info(\"b\"); } }»", true)]
        [DataRow("void M() «{ Log.Info(\"a\"); Run(); }»", false)]
        [DataRow("void M() «{ if (a > 1) { Log.Info(\"a\"); } }»", false)]
        [DataRow("void M() { if (a > 1) «{ Log.Info(\"a\"); }» }", true)]
        [DataRow("void M() «{ }»", false)]
        public void Holds_Block_IsTrueOnlyWhenAllOfItMatches(string member, bool expected)
        {
            new ExcludedCode(@"^Log\.").Holds(Marked(member)).ShouldBe(expected);
        }

        /// <summary>
        /// Whether the expression matches anything in a file does not depend on whether there is something to mutate.
        /// </summary>
        [TestMethod]
        [DataRow(@"^Log\.", true)]
        [DataRow(@"^return;$", true)]
        [DataRow(@"^Lgo\.", false)]
        [DataRow(@"class", false)]
        public void MatchesAnyIn_TellsWhetherACodeMatches(string expression, bool expected)
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText("class A { void M() { Log.Info(); return; } }").GetRoot();

            new ExcludedCode(expression).MatchesAnyIn(root).ShouldBe(expected);
        }

        // The node between « and » in the member of a class. When several have the same place, it is the outermost.
        private static SyntaxNode Marked(string member)
        {
            string text = "class A { " + member + " }";
            int start = text.IndexOf('«');
            int end = text.IndexOf('»') - 1;
            SyntaxNode root = CSharpSyntaxTree.ParseText(text.Replace("«", "").Replace("»", "")).GetRoot();
            return root.DescendantNodes().First(node => node.SpanStart == start && node.Span.End == end);
        }
    }
}
