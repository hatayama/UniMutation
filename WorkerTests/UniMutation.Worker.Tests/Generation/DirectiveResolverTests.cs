using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;

namespace UniMutation.Worker.Tests.Generation
{
    [TestClass]
    public sealed class DirectiveResolverTests
    {
        /// <summary>
        /// Text without directives is written exactly as the tree holds it, line ends included.
        /// </summary>
        [TestMethod]
        [DataRow("class A\n{\n    // note\n    int M() => 1;\n}\n")]
        [DataRow("class A\r\n{\r\n    /* note */\r\n    int M() => 1;\r\n}\r\n")]
        public void Write_TextWithoutDirectives_IsTheTreesText(string source)
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();

            DirectiveResolver.Write(root).ShouldBe(source);
        }

        /// <summary>
        /// A directive that stays starts a line even when the tree puts code in front of it on the same line, and the
        /// new line follows the file's line ends.
        /// </summary>
        [TestMethod]
        [DataRow("\n")]
        [DataRow("\r\n")]
        public void Write_DirectiveAfterCodeOnItsLine_StartsALine(string newLine)
        {
            string source = "class A\n{\n    void M()\n    {\n        int a = 1;\n#pragma warning disable CS0219\n        int b = 2;\n    }\n}\n"
                .Replace("\n", newLine);
            SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();
            SyntaxToken semicolon = root.DescendantNodes().OfType<LocalDeclarationStatementSyntax>().First().SemicolonToken;
            SyntaxNode joined = root.ReplaceToken(semicolon, semicolon.WithTrailingTrivia());

            string text = DirectiveResolver.Write(joined);

            text.ShouldContain("int a = 1;" + newLine + "#pragma warning disable CS0219");
        }
    }
}
