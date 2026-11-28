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
    public sealed class TokenSeparatorTests
    {
        /// <summary>
        /// A token built without trivia, such as a return keyword from the syntax factory, which carries only an empty
        /// elastic marker, is separated from the token after it.
        /// </summary>
        [TestMethod]
        public void SeparateAll_BuiltTokenWithAnElasticMarker_IsSeparated()
        {
            SyntaxNode statement = SyntaxFactory.ReturnStatement(SyntaxFactory.IdentifierName("a"));
            statement.ToFullString().ShouldBe("returna;");

            TokenSeparator.SeparateAll(statement).ToFullString().ShouldBe("return a;");
        }

        /// <summary>
        /// Two tokens that only directives resolved out of the written text keep apart, with the code they leave out,
        /// are separated, so the written text does not join them.
        /// </summary>
        [TestMethod]
        public void SeparateAll_TokensApartOnlyByResolvedDirectives_AreSeparated()
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText(
                "class A\n{\n    int M(int a)\n    {\n        return\n#if NEVER\n0;\n#else\na;\n#endif\n    }\n}\n").GetRoot();
            SyntaxToken keyword = root.DescendantNodes().OfType<ReturnStatementSyntax>().Single().ReturnKeyword;
            SyntaxNode joined = root.ReplaceToken(keyword, keyword.WithTrailingTrivia());

            string text = DirectiveResolver.Write(TokenSeparator.SeparateAll(joined));

            text.ShouldContain("return a;");
        }

        /// <summary>
        /// Tokens that whitespace or a directive that stays keeps apart are left as they are.
        /// </summary>
        [TestMethod]
        [DataRow("class A\n{\n    int M(int a)\n    {\n        return a;\n    }\n}\n")]
        [DataRow("class A\n{\n    int M(int a)\n    {\n        return\n#pragma warning disable CS0219\na;\n    }\n}\n")]
        public void SeparateAll_TokensKeptApart_AreLeftAsTheyAre(string source)
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText(source).GetRoot();

            TokenSeparator.SeparateAll(root).ToFullString().ShouldBe(source);
        }
    }
}
