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
   and drops the rest. Every `using Microsoft.Extensions.Logging;` was replaced with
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
After the removals below, 447 test cases remain (446 run; 1 is ignored upstream).

### Tests not ported

14 test methods, all `[TestMethod]` without data rows, so 14 test cases.

Depend on code that was not ported (2):

- `CSharpRollbackProcessTests.ShouldRollbackIssueInExpression` and
  `CSharpRollbackProcessTests.ShouldRollbackAllMutationsInsideAExpressionBodyMethod`: they drive the rollback
  through `CsharpCompilingProcess`, `MutationTestInput` and `SourceProjectInfo`. The `using` directives for
  `Stryker.Core.MutationTest` and `Stryker.Core.ProjectComponents.SourceProjects` were removed with them.
- Not a test, but removed for the same reason: `AssertExtensions.ShouldContainFile`, which needs
  `System.IO.Abstractions.TestingHelpers.MockFileSystem`.

Their input C# cannot be parsed by Roslyn 4.3 (12):

- Collection expressions (C# 12), in `CsharpMutantOrchestratorTests`:
  `ShouldMutateImplicitCollectionExpressionInMethod`, `ShouldMutateUsedCollectionExpression`,
  `ShouldMutateSpreadCollectionExpression`, `ShouldMutateNonConstatCollectionExpression`,
  `ShouldMutateCollectionExpressionLocalsInMethod`, `ShouldMutateNestedImplicitCollectionExpression`,
  `ShouldMutateNestedExplicitCollectionExpression`, `ShouldMutateImplicitCollectionExpressionParameter`,
  `ShouldMutateCollectionExpressionSpanProperty`, `ShouldMutateCollectionExpressionInManyForms`;
  and `NullCoalescingExpressionMutatorTests.ShouldMutateCollectionExpressions`.
- A lambda parameter with a modifier but no type, `(out result) =>` (C# 14):
  `CsharpMutantOrchestratorTests.ShouldInitializeOutVarsForLambdas`.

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
