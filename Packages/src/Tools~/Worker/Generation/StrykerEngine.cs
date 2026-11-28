using System;
using System.Collections.Generic;
using System.Linq;
using Stryker.Abstractions;
using Stryker.Abstractions.Options;
using Stryker.Configuration.Options;
using Stryker.Core.InjectedHelpers;
using Stryker.Core.Mutants;
using Stryker.Core.Mutators;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Builds the Stryker.NET orchestrator the way UniMutation uses it: the mutators for the supported types,
    /// mutants selected through the generated switch, and no coverage instrumentation.
    /// </summary>
    internal static class StrykerEngine
    {
        /// <summary>
        /// The mutator types UniMutation supports: every type of the ported mutators. Regex and CollectionExpression are
        /// left out because their mutators were not ported.
        /// </summary>
        public static readonly IReadOnlyCollection<Mutator> SupportedTypes = new[]
        {
            Mutator.Arithmetic, Mutator.Equality, Mutator.Logical, Mutator.Boolean, Mutator.Bitwise, Mutator.Assignment,
            Mutator.Unary, Mutator.Update, Mutator.String, Mutator.NullCoalescing, Mutator.Conditional, Mutator.Checked,
            Mutator.Linq, Mutator.Initializer, Mutator.Statement, Mutator.Block, Mutator.Math, Mutator.StringMethod,
        };

        // The generated switch defines MutantContext in this namespace. global:: keeps a namespace or type named
        // UniMutation in the user's code from capturing the lookup, as in the selector.
        private const string HelperNamespace = "global::UniMutation.Generated";

        /// <summary>
        /// Creates an orchestrator that produces only <paramref name="mutatorTypes"/>, given as Stryker mutator names.
        /// </summary>
        /// <exception cref="ArgumentException">The list is empty, or a name is not one of <see cref="SupportedTypes"/>.</exception>
        public static CsharpMutantOrchestrator CreateOrchestrator(IReadOnlyCollection<string> mutatorTypes)
        {
            IReadOnlyCollection<Mutator> allowedTypes = ParseTypes(mutatorTypes);
            CodeInjection injection = new CodeInjection
            {
                SelectorExpression = SwitchSource.SelectorExpression,
                HelperNamespace = HelperNamespace,
            };
            // OptimizationMode None keeps Stryker from adding coverage markers to static constructors and static
            // field initializers; property initializers are still wrapped, which the switch source handles.
            StrykerOptions options = new StrykerOptions
            {
                MutationLevel = MutationLevel.Complete,
                OptimizationMode = OptimizationModes.None,
            };
            // Stryker's own default list, in its order, without the two mutators that were not ported. The filter goes by
            // the type of each mutation, not by the mutator, so a mutator can add mutants to another requested type: the
            // negated if and while conditions are Boolean, and the pattern mutators are Equality and Logical.
            IMutator[] mutators = new IMutator[]
            {
                new BinaryExpressionMutator(),
                new RelationalPatternMutator(),
                new BinaryPatternMutator(),
                new StringMethodMutator(),
                new StringMethodToConstantMutator(),
                new BlockMutator(),
                new BooleanMutator(),
                new ConditionalExpressionMutator(),
                new AssignmentExpressionMutator(),
                new PrefixUnaryMutator(),
                new PostfixUnaryMutator(),
                new CheckedMutator(),
                new LinqMutator(),
                new StringMutator(),
                new StringEmptyMutator(),
                new InterpolatedStringMutator(),
                new NegateConditionMutator(),
                new InitializerMutator(),
                new ObjectCreationMutator(),
                new ArrayCreationMutator(),
                new StatementMutator(),
                new NullCoalescingExpressionMutator(),
                new MathMutator(),
                new IsPatternExpressionMutator(),
            }.Select(mutator => (IMutator)new TypeFilteringMutator(mutator, allowedTypes)).ToArray();
            return new CsharpMutantOrchestrator(new MutantPlacer(injection), mutators, options);
        }

        private static IReadOnlyCollection<Mutator> ParseTypes(IReadOnlyCollection<string> mutatorTypes)
        {
            if (mutatorTypes.Count == 0)
            {
                throw new ArgumentException("At least one mutator type is required.", nameof(mutatorTypes));
            }

            List<Mutator> types = new List<Mutator>();
            foreach (string name in mutatorTypes)
            {
                // IsDefined rejects numeric strings, which Enum.TryParse would accept.
                if (!Enum.TryParse(name, false, out Mutator type) || !Enum.IsDefined(typeof(Mutator), type) ||
                    type.ToString() != name || !SupportedTypes.Contains(type))
                {
                    throw new ArgumentException(
                        "Unsupported mutator type '" + name + "'. Supported: " + string.Join(", ", SupportedTypes) + ".",
                        nameof(mutatorTypes));
                }

                types.Add(type);
            }

            return types.Distinct().ToList();
        }
    }
}
