using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Stryker.Abstractions;
using Stryker.Abstractions.Options;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Passes on only the mutations of the allowed types from a Stryker mutator. One Stryker mutator can produce
    /// several types (the binary expression mutator makes arithmetic, equality, logical and bitwise mutations), so
    /// choosing mutators alone cannot select types.
    /// </summary>
    internal sealed class TypeFilteringMutator : IMutator
    {
        private readonly IMutator inner;
        private readonly IReadOnlyCollection<Mutator> allowedTypes;

        public TypeFilteringMutator(IMutator inner, IReadOnlyCollection<Mutator> allowedTypes)
        {
            this.inner = inner;
            this.allowedTypes = allowedTypes;
        }

        public IEnumerable<Mutation> Mutate(SyntaxNode node, SemanticModel semanticModel, IStrykerOptions options)
        {
            return inner.Mutate(node, semanticModel, options).Where(mutation => allowedTypes.Contains(mutation.Type));
        }
    }
}
