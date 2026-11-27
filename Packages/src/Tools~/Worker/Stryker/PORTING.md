# Porting notes for the Stryker.NET code

UniMutation reuses the mutation generation, mutant placement and compile-error rollback of
[Stryker.NET](https://github.com/stryker-mutator/stryker-net) (Apache-2.0).
This file records what was copied and every change made to it, so the copy can be compared with
upstream and updated.

## Source

- Repository: https://github.com/stryker-mutator/stryker-net
- Commit: `8072f0c`
- Code: 131 files under `src/`, copied with their relative paths into this folder
  (for example `src/Stryker.Core/Stryker.Core/Mutants/MutantPlacer.cs` →
  `Stryker.Core/Stryker.Core/Mutants/MutantPlacer.cs`). 2 of them were deleted again (see below), so 129 remain.
- Tests: copied into `WorkerTests/UniMutation.Worker.Tests/Stryker/` (see "Tests").

Every copied file starts with two lines that name its upstream path and state that it was modified.
`Shims/` holds UniMutation's own code that replaces parts of Stryker.NET that were not copied.

## Why the code needs changes

The worker is compiled by the C# compiler bundled with Unity (Roslyn 4.3 on Unity 6000.0 to 6000.3) with
`-langversion:10`, against the .NET 6 runtime bundled with Unity, and without NuGet packages.
Stryker.NET targets a recent .NET and C# 12+, and uses `Microsoft.Extensions.Logging`.

## Changes to the code

1. `Stryker.Core/Stryker.Core/Mutants/CsharpMutantOrchestrator.cs`: removed `new RegexMutator(),` and
   `new CollectionExpressionMutator(),` from `DefaultMutatorList()`. Their files were not copied
   (the regex mutator depends on a regex parser package; collection expressions do not exist in C# 10).
2. `Stryker.Core/Stryker.Core/Mutators/NullCoalescingExpressionMutator.cs`: removed
   ` || node.Right.IsKind(SyntaxKind.CollectionExpression)` (the syntax kind does not exist in Roslyn 4.3).
3. `Shims/AbstractionsShims.cs`: empty `ILogOptions`, `IExclusionPattern` and `IFilePattern` interfaces that
   the copied option interface mentions. `using Stryker.Configuration;` in `BaseMutantOrchestrator.cs` stays,
   because `Stryker.Configuration/IdProvider.cs` (copied) provides `BasicIdProvider`.
4. `Shims/Logging.cs`: a minimal logging API in the namespace `UniMutation.Worker.StrykerShims` with the
   members the copied code calls. It writes warnings and above to standard error with a `[Stryker] ` prefix
   and drops the rest. `CreateLogger<T>()` asks the factory it is called on, as the real package does.
   Every `using Microsoft.Extensions.Logging;` was replaced with
   `using UniMutation.Worker.StrykerShims;`. `Stryker.Utilities/Logging/ApplicationLogging.cs` now defaults
   `LoggerFactory` to the shim's `LoggerFactory`.
5. `Shims/StrykerOptions.cs`: a plain `StrykerOptions : IStrykerOptions` in `Stryker.Configuration.Options`
   with the same accessors as the interface. Defaults are C# defaults, except
   `MutationLevel = Standard` and `OptimizationMode = None`.
6. `Stryker.Core/Stryker.Core/InjectedHelpers/CodeInjection.cs`: no longer reads `MutantControl.cs` from
   embedded resources. The selector is the constant `"Stryker.MutantControl.IsActive(ID)"`.
   `MutantHelpers`, `GetHelpersSyntaxTreesToInject` and `GetSourceFromResource` were removed.
   `SelectorExpression` and `HelperNamespace` became `{ get; init; }` so UniMutation can set its own switch
   expression; the default constructor still picks a random `Stryker...` namespace as before.
7. Deleted `Stryker.Core/Stryker.Core/InjectedHelpers/MutantControl.cs` and
   `Stryker.Core/Stryker.Core/InjectedHelpers/Coverage/MutantContext.cs`. They are the helper sources
   Stryker.NET injects into the mutated assembly; UniMutation generates its own switch instead.
   The mutated code still refers to `<HelperNamespace>.MutantContext`: every property initializer is wrapped in
   `MutantContext.TrackValue(() => ...)` whatever the options say, and with coverage-based optimization static
   constructors and static field initializers use `new MutantContext()` in a `using` and `TrackValue` too.
   So the generated switch source must also define a `MutantContext` class in `HelperNamespace` with the same
   members as the deleted file: a parameterless constructor, `Dispose()`, `static bool InStatic()` and
   `static T TrackValue<T>(Func<T> builder)`.

8. `Stryker.Core/Stryker.Core/InjectedHelpers/CodeInjection.cs`: `GetContextClassConstructor` and
   `GetContextClassAccessExpression` build the helper namespace with `SyntaxFactory.ParseName(HelperNamespace)`
   in place of `SyntaxFactory.IdentifierName(HelperNamespace)`. Upstream always uses a single identifier
   (`Stryker` plus random characters), for which both give the same node. UniMutation uses
   `global::UniMutation.Generated`; as one identifier token, that name does not bind when the mutated syntax
   trees are compiled in memory (CS0103), which is how the rollback compiles them.

9. `Stryker.Core/Stryker.Core/Mutators/BinaryExpressionMutator.cs`: the replacement operator is built by a new
   `Binary` method, which puts an operand in parentheses when it binds looser than the new operator (the left
   one) or not tighter than it (the right one; every mutated operator is left-associative). Upstream compiles the
   mutated syntax trees directly, so their text never has to read back as the same tree. UniMutation writes
   the trees out as text for Unity to compile, and without the parentheses a replacement such as `&&` for the
   last `||` of `a || b || c` reads back as `a || (b && c)`, another expression than the recorded mutant.
   Replacements whose operands already bind tighter are unchanged.

10. `Stryker.Core/Stryker.Core/Mutators/MathMutator.cs`: with a semantic model, a call such as `Math.Floor(x)` is
    checked by the type of the called method. Upstream checks the containing type of the receiver `Math`, which is
    the type `System.Math` itself and has no containing type, so no `Math.X(...)` call was ever mutated; only calls
    under `using static System.Math;` were. The upstream tests of member calls pass no semantic model, which takes
    the text-based branch, so they did not show it.

11. `Stryker.Core/Stryker.Core/Instrumentation/IfInstrumentationEngine.cs`,
    `Stryker.Core/Stryker.Core/Instrumentation/ConditionalInstrumentationEngine.cs` and
    `Stryker.Core/Stryker.Core/Mutants/MutationStore.cs`: the trivia in front of a switched statement, block or
    expression is written once, in front of the injected `if`, conditional or block. Upstream also kept it on the
    mutated copy of a statement or block, on the original expression inside the conditional, and after the opening
    brace of the block made to hold an `if`. Compiled directly, the copies do no harm; written out as text, a
    directive such as `#else` in that trivia comes out twice or after a brace, which does not compile (CS1028,
    CS1040).

12. `Stryker.Core/Stryker.Core/Mutators/IsPatternExpressionMutator.cs` and
    `Stryker.Core/Stryker.Core/Mutators/BinaryPatternMutator.cs`: a pattern mutant is built so that its text reads
    back as the same tree, for the same reason as change 9. `x is not T` without `not` is parsed again, because the
    parser reads `x is T` as the older is-type check, not as a pattern. A `not` put in front of an `and`/`or`
    pattern gets parentheses, since `not A or B` reads as `(not A) or B`. An `and`/`or` pattern whose operator is
    changed puts an operand that is itself an `and`/`or` pattern in parentheses, and itself too when its parent is
    one: a pattern mutant is switched with the whole `is` expression, so nothing else keeps it apart.

13. `Stryker.Core/Stryker.Core/Mutators/BinaryExpressionMutator.cs`: besides its operands (change 9), a replacement
    that binds looser than the operator around it, such as `||` for `&&` or `|` for `&`, is put in parentheses. A
    mutant switched inside the expression is in the parentheses of the conditional anyway, but one switched at the
    statement level, because its operands declare a variable, is written in place, where `a || b && c` with `&&`
    replaced would read as `(a || b) || c`.

14. `Stryker.Core/Stryker.Core/Helpers/RoslynHelper.cs` and
    `Stryker.Core/Stryker.Core/Instrumentation/ConditionalInstrumentationEngine.cs`: a replacement put into a copy of
    the code takes the trivia of the code it replaces when the copied code closes every directive it opens, and the
    conditional takes the trivia off both of its branches. Most mutators build the replacement with whitespace only,
    so a mutated copy of a statement or a block lost a directive in front of the mutated code but kept the ones after
    it, such as the `#endif` of a declaration that a `#if`/`#else` cuts after its `=`. When the directives end after
    the copied code, the replacement keeps its own trivia, so only the original copy, written last, holds them and the
    end after both copies closes them once. The array initializer mutator keeps the trivia instead, which wrote a
    directive inside the conditional, after its `?`. Each of these does not compile as text (CS1027, CS1028, CS1040).

15. `Stryker.Core/Stryker.Core/Instrumentation/EndingReturnEngine.cs`: the return added at the end of a method ends
    its line when a directive is in front of the method's closing brace. Otherwise the directive followed the return
    on the same line, which does not compile as text (CS1040).

### Syntax rewritten to C# 10

The meaning of each rewrite is unchanged.

- Primary constructors → an ordinary constructor and a `private readonly` field (or a `base(...)` call):
  `Stryker.Abstractions/Exceptions/CompilationException.cs`, `Stryker.Abstractions/Exceptions/NoTestProjectsException.cs`,
  `Stryker.Core/Stryker.Core/Mutants/MutantPlacer.cs`, `Stryker.TestRunner/Tests/WrappedGuidsEnumeration.cs`.
- Collection expressions → the collection the target type implies:
  - `List<T>`, `HashSet<T>`, `Dictionary<K, V>` and `Collection<T>` targets → `new ...()` or a collection
    initializer: `CSharpRollbackProcess.cs`, `CsharpMutantOrchestrator.cs`, `MutantPlacer.cs`,
    `MutationStore.cs`, `LinqMutator.cs`, `StatementMutator.cs`.
  - `IEnumerable<T>` targets → `new[] { ... }`, or `Array.Empty<T>()` when empty:
    `MutantPlacer.cs`, `BinaryPatternMutator.cs`, `MathMutator.cs`, `RelationalPatternMutator.cs`,
    `StringEmptyMutator.cs`, `SyntaxNodeOrchestrator.cs`, `DefaultInitializationEngine.cs`.
  - The spread in `RoslynHelper.GetPreviousSiblings` → `.ToArray()`, which keeps the eager evaluation.
- List patterns `x is [T y]` → `x.Count == 1 && x[0] is T y`:
  `StaticInstrumentationEngine.cs`, `BaseFunctionOrchestrator.cs` (which also checks `block != null`
  in place of the `?.`).

## Tests

Copied from `src/Stryker.Core/Stryker.Core.UnitTest/` into `WorkerTests/UniMutation.Worker.Tests/Stryker/`
with their relative paths:

- `Mutants/`: `CsharpMutantOrchestratorTests.cs`, `MutantOrchestratorTestsBase.cs`, `MutantPlacerTests.cs`,
  `MutantTests.cs`, `StrykerCommentTests.cs`
- `Mutators/`: every file except `RegexMutatorTest.cs` and `CollectionExpressionMutatorTests.cs`
  (their mutators were not ported)
- `Compiling/CSharpRollbackProcessTests.cs`
- `TestBase.cs`, `AssertExtensions.cs`

Each file starts with the same two-line notice as the code, and `using Microsoft.Extensions.Logging;` was
replaced with `using UniMutation.Worker.StrykerShims;`.
After the changes below, 448 test cases remain (447 run; 1 is ignored upstream).

### Tests changed

- `CsharpMutantOrchestratorTests.ShouldInitializeOutVarsForLambdas`: the input lambda `(out result) =>` uses a
  C# 14 form that Roslyn 4.3 cannot parse, so it became `(out bool result) =>`, and the expected output initializes
  with `default(bool)`. It is the only test that covers the out-parameter initialization of lambdas.
- `CsharpMutantOrchestratorTests.ShouldControlLocalDeclarationMutationAtTheBlockLevel`: the expected output now
  mutates `Math.Log(value, 1024)` to `Math.Exp` and `Math.Pow`, and the later mutants are numbered two higher. Upstream
  expected no mutant there only because of the `MathMutator` check fixed in change 10.
- `CsharpMutantOrchestratorTests.ShouldMutateChainedMutations`: the expected output has the replacement
  `value != null || !flag1` of mutant 5 in parentheses, which change 13 adds because it sits under `&&`.

### Tests not ported

13 test methods, all `[TestMethod]` without data rows, so 13 test cases.

Depend on code that was not ported (2):

- `CSharpRollbackProcessTests.ShouldRollbackIssueInExpression` and
  `CSharpRollbackProcessTests.ShouldRollbackAllMutationsInsideAExpressionBodyMethod`: they drive the rollback
  through `CsharpCompilingProcess`, `MutationTestInput` and `SourceProjectInfo`. The `using` directives for
  `Stryker.Core.MutationTest` and `Stryker.Core.ProjectComponents.SourceProjects` were removed with them.
- Not a test, but removed for the same reason: `AssertExtensions.ShouldContainFile`, which needs
  `System.IO.Abstractions.TestingHelpers.MockFileSystem`.

Their input C# cannot be parsed by Roslyn 4.3 (11):

- Collection expressions (C# 12), in `CsharpMutantOrchestratorTests`:
  `ShouldMutateImplicitCollectionExpressionInMethod`, `ShouldMutateUsedCollectionExpression`,
  `ShouldMutateSpreadCollectionExpression`, `ShouldMutateNonConstatCollectionExpression`,
  `ShouldMutateCollectionExpressionLocalsInMethod`, `ShouldMutateNestedImplicitCollectionExpression`,
  `ShouldMutateNestedExplicitCollectionExpression`, `ShouldMutateImplicitCollectionExpressionParameter`,
  `ShouldMutateCollectionExpressionSpanProperty`, `ShouldMutateCollectionExpressionInManyForms`;
  and `NullCoalescingExpressionMutatorTests.ShouldMutateCollectionExpressions`.

## Updating from upstream

1. Clone stryker-net with full history into a temporary folder (`<tmp>/stryker-net`).
2. `git -C <tmp>/stryker-net diff <pinned commit> <new commit> -- <the upstream paths of the ported files> > <tmp>/upstream.patch`
   (put the test files into a separate patch).
3. In this repository, run `git fetch <tmp>/stryker-net <pinned commit>` so the three-way apply finds the
   original blobs. Do not create a branch.
4. `git apply -3 -p2 --directory='Packages/src/Tools~/Worker/Stryker' <tmp>/upstream.patch`.
   For the tests use `-p4 --directory='WorkerTests/UniMutation.Worker.Tests/Stryker'`.
5. Resolve the conflicts. They are mostly the lines rewritten to C# 10 and the changes listed above.
   Rewrite any new C# 11+ syntax the same way as above.
6. Check that `sh scripts/test-worker.sh` and `sh scripts/build-worker-unity.sh <unityVersion> <outDir>` pass.
7. Update the pinned commit and the change list in this file.
