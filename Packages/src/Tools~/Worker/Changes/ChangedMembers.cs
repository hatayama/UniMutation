using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Tells which code of the changed sources is in a member, such as a method or a property, that changed itself. The code
    /// is compared as it is compiled, so comments, line breaks and the place in the file do not count.
    /// </summary>
    internal sealed class ChangedMembers
    {
        // By path, the members that the source had before, by the type that they were in.
        private readonly IReadOnlyDictionary<string, ILookup<string, SyntaxNode>> before;
        private readonly Dictionary<SyntaxNode, bool> hasChanged = new Dictionary<SyntaxNode, bool>();

        public ChangedMembers(IEnumerable<ChangedSource> sources, CSharpParseOptions parseOptions)
        {
            before = sources.ToDictionary(
                source => source.Path,
                source => MembersByType(CSharpSyntaxTree.ParseText(source.TextBefore ?? "", parseOptions).GetRoot()),
                StringComparer.Ordinal);
        }

        /// <summary>
        /// Whether <paramref name="node"/>, from one of the changed sources as they are now, is in a member that is new or whose
        /// code changed. Code in no member counts as changed.
        /// </summary>
        public bool Contains(SyntaxNode node)
        {
            SyntaxNode? member = node.AncestorsAndSelf().FirstOrDefault(IsMember);
            if (member == null)
            {
                return true;
            }

            if (!hasChanged.TryGetValue(member, out bool changed))
            {
                changed = !before[node.SyntaxTree.FilePath][TypeOf(member)].Any(old => SyntaxFactory.AreEquivalent(old, member, false));
                hasChanged[member] = changed;
            }

            return changed;
        }

        private static ILookup<string, SyntaxNode> MembersByType(SyntaxNode root)
        {
            return root.DescendantNodes().Where(IsMember).ToLookup(TypeOf);
        }

        // A type inside another is no member here: its own members are looked at one by one.
        private static bool IsMember(SyntaxNode node)
        {
            return node.Parent is BaseTypeDeclarationSyntax && node is MemberDeclarationSyntax && node is not BaseTypeDeclarationSyntax;
        }

        // The types and namespaces around the member. The same code in another type can do something else.
        private static string TypeOf(SyntaxNode member)
        {
            return string.Join(".", member.Ancestors().Select(Name).Where(name => name.Length > 0));
        }

        private static string Name(SyntaxNode node)
        {
            return node switch
            {
                TypeDeclarationSyntax type => type.Identifier.ValueText + "`" + (type.TypeParameterList?.Parameters.Count ?? 0),
                BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
                BaseNamespaceDeclarationSyntax space => space.Name.ToString(),
                _ => "",
            };
        }
    }
}
