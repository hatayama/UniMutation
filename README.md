# UniMutation

Mutation testing for Unity Test Framework (EditMode).

UniMutation plants small faults (mutants) in your production code, runs your tests against each
one, and reports which faults the tests catch and which survive. A survived mutant points at a
missing assertion or a test gap; a test that kills no mutant is a candidate for removal.

## Status

Early development. Runs on macOS, Linux and Windows, with EditMode tests only.

## Requirements

- Unity 2022.3 or later, on macOS, Linux or Windows.
- The Test Framework package (`com.unity.test-framework`) 1.4.6 or later. If `Packages/manifest.json` names an older
  version, raise it: the version there wins over the one this package asks for.
- The code to mutate is an assembly with its own assembly definition (`.asmdef`). The assembly is
  under `Assets/`, or in an embedded or local package.
- Its tests are EditMode tests in one or more test assemblies.
- The Unity Editor is closed while a run goes on. The run opens the project in batchmode, and Unity
  does not open a project twice. The window closes the Editor for you.

## Install

In the Package Manager, choose **Add package from git URL** and enter:

```
https://github.com/hatayama/UniMutation.git?path=Packages/src
```

Or add it to `Packages/manifest.json`:

```json
"io.github.hatayama.unimutation": "https://github.com/hatayama/UniMutation.git?path=Packages/src"
```

To stay on one release, end the URL with its tag, such as `?path=Packages/src#v0.10.0`.

## Use the window

Open **Window > UniMutation** in the Editor. The window keeps its settings in
`ProjectSettings/UniMutationSettings.json`, which you can commit to share them with the project.

- **Target**: the assembly to mutate, from the project's own assembly definitions (those under `Assets` and in
  embedded or local packages).
- **Tests**: the test assemblies that test the target. Only their EditMode tests run.
- **Mutators**: the mutator types to use. **Use defaults** picks the standard ones (all but Math and StringMethod).
- **Options**: the output folder (empty uses a new folder under `Library/UniMutation/reports`) and the numbers of
  [the options of `run`](#commands). A number left at 0 uses the default.

**Save** writes the settings, or lists what keeps them from starting a run. **Dry run** lists the mutants in this
Editor without changing the project and shows how many there are of each status; the table goes to a new folder under
`Library/UniMutation/dry-runs`.

**Run** offers to save the modified scenes, saves the assets, then checks the run with the launcher's `check` while
the Editor is still open, so a bad setting or an output folder that is not empty is shown in the window. After you
confirm, Unity closes, the launcher runs the mutants in batchmode, and the project opens again when the run ends. The
window then opens with the result of the last run, and why it did not finish when the Editor gave a reason, and the
HTML report opens when the run finished. On macOS and Linux
the launcher's output goes to `Library/UniMutation/window-run.log`.

While a run that did not finish has left its session in `Library/UniMutation/session`, the window shows the `restore`
and `resume` commands and does not list or run mutants.

The run from the window has been checked by hand on macOS only; on Windows and Linux it is untested on real machines.

## Use a terminal

The window runs the scripts that come with the package, and you can run them yourself: `uni-mutation.sh` on macOS and
Linux, `uni-mutation.ps1` on Windows. After Unity has resolved the package, they are in the package cache, in
`<PROJECT_ROOT>/Library/PackageCache/io.github.hatayama.unimutation@<HASH>/Tools~/`.

`<HASH>` changes with the version. After you have changed the version in `Packages/manifest.json`, or pulled such a change, open
the project in Unity once: only Unity installs the new version, and until then the old script is still there. The script notices
that and refuses `run`, `dry-run` and `check`.

The script uses the Unity Editor of the project's version, where Unity Hub installs it. If yours is somewhere else, name its
binary with `--unity`, such as `<FOLDER>/Unity.app/Contents/MacOS/Unity` on macOS, `<FOLDER>/Editor/Unity` on Linux, or
`<FOLDER>\Editor\Unity.exe` on Windows. The first time, the script builds a small launcher with the C# compiler of that Editor.
It keeps the launcher in `<PROJECT_ROOT>/Library/UniMutation/launcher/`, and runs it.

### macOS and Linux

```sh
UNIMUTATION="$(ls -d <PROJECT_ROOT>/Library/PackageCache/io.github.hatayama.unimutation@*)/Tools~/uni-mutation.sh"
sh "$UNIMUTATION" dry-run --project <PROJECT_ROOT> --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY>
```

On a Linux machine without a display, add `--nographics` to `run`, `resume` and `dry-run`.

### Windows

Run the script with Windows PowerShell:

```powershell
$UniMutation = (Resolve-Path '<PROJECT_ROOT>\Library\PackageCache\io.github.hatayama.unimutation@*\Tools~\uni-mutation.ps1').Path
powershell -NoProfile -ExecutionPolicy Bypass -File $UniMutation dry-run --project <PROJECT_ROOT> --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY>
```

Windows PowerShell 5.1 drops an empty string argument when it starts a program, so leave an option out instead of
passing `""` to it.

### Commands

`sh "$UNIMUTATION" --help` explains all the commands and options, and shows which version this is.

The commands are the same on every OS. The examples use the macOS and Linux form. On Windows, put
`powershell -NoProfile -ExecutionPolicy Bypass -File $UniMutation` in place of `sh "$UNIMUTATION"`, and end a
continued line with a backtick (`` ` ``) instead of `\`, which PowerShell would pass on as an argument.

```sh
# List the mutants without changing the project.
sh "$UNIMUTATION" dry-run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY>[,<TEST_ASSEMBLY>...]

# Mutate the target, run the tests that reach it against every mutant, write the reports, and put the files back.
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY>

# Mutate only what changed on this branch.
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --since origin/main

# Run only the mutants that no test detected in an earlier run, after changing the tests.
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --only-missed <REPORT_FOLDER>

# Mutate several assemblies in one run.
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY>,<TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY>

# Only mutate the target and stop; run the mutants later with resume.
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --prepare-only
sh "$UNIMUTATION" resume --project <PROJECT_ROOT>

# Check the launcher's options, the output folder and the session as run would, without launching Unity or creating
# the output folder. The assembly names and the options the Editor reads are checked when run starts.
sh "$UNIMUTATION" check --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY>

# Put back the files of a run that was stopped or could not restore them.
sh "$UNIMUTATION" restore --project <PROJECT_ROOT>
```

The reports go to `<PROJECT_ROOT>/Library/UniMutation/reports/<YYYYMMDD-HHMMSS>/` unless you pass
`--output <DIR>`. The output folder has to be empty or missing. `dry-run` writes `dry-run.tsv` there,
with the same columns as `outcomes.tsv` and the columns of the run left empty, and prints how many mutants there are
of each status.

| Option | Default | Meaning |
|---|---|---|
| `--output <DIR>` | see above | Where the reports go. |
| `--guard-seconds N` | 2 | Each test of a mutant may take this much longer than without mutants before the guards in the mutated code stop it. |
| `--run-seconds N` | 20 | The tests of a mutant may take half again as long as they took without mutants, and this long on top, before the run is cancelled. With `--find-useless-tests` this holds for each test. What runs between two tests, such as a one-time setup, does not count for the tests. It may take half again as long as the longest such time without mutants, and this long on top. Nothing may leave the main thread waiting for longer than its own share either. The run without mutants has no such limit. |
| `--log-limit N` | 10000 | Each test of a mutant may write this many log messages before the run is stopped. |
| `--stale-seconds N` | 45 | The watchdog kills an Editor that has not answered for this long, and on top for half again as long as the running test took without mutants. In the run without mutants it waits ten minutes on top. When it kills the Editor there, the message names the test that had started last. |
| `--memory-limit-mb N` | 8192 | The watchdog kills an Editor that uses more memory than this together with the processes it started. Memory that the system has compressed or swapped out counts too. When that happens in the first Editor, which has also compiled the mutated code, the same tests run again in a new one. |
| `--startup-seconds N` | 600 | The watchdog kills an Editor that has not started the run after this long. |
| `--mutators <a,b>` | all but Math and StringMethod | The kinds of mutation to use, separated by commas; see [Mutations](#mutations). Also for `dry-run`. |
| `--since <REVISION>` | the whole target | Mutate only the methods and other members that changed since a git revision; see [Mutate only what changed](#mutate-only-what-changed). Also for `dry-run`. |
| `--only-missed <REPORT_FOLDER>` | all the mutants | Run only the mutants that no test detected in an earlier run; see [Run only what was missed](#run-only-what-was-missed). Also for `dry-run`. |
| `--exclude <REGEX>` | none | Do not mutate the files of the target whose paths match; see [Leave files out](#leave-files-out). Also for `dry-run`. |
| `--exclude-code <REGEX>` | none | Do not mutate the statements that match, such as calls of a logger; see [Leave code out](#leave-code-out). Also for `dry-run`. |
| `--test-filter <REGEX>` | all the tests | Run only the tests whose names match; see [Run only some of the tests](#run-only-some-of-the-tests). |
| `--find-useless-tests` | off | Only look for tests that never fail, which takes far less time than a whole run; see [Find useless tests](#find-useless-tests). |
| `--prepare-only` | off | Stop after mutating the target. |
| `--nographics` | off | Launch Unity with `-nographics`, for Linux machines without a display. |

A watchdog launches the Editor and relaunches it when a mutant freezes it, crashes it or uses too
much memory. The run continues where it stopped, and the mutant that brought the Editor down is
recorded with the reason.

A run keeps macOS and Windows from going to sleep by themselves because nobody uses the computer. When it sleeps all the same, for
example because you close a laptop, the run goes on afterwards. The tests that were running at that moment run again, with the same
mutant, because their result says nothing: on Windows, for example, the clocks go on in a sleep, so a test seems to hang. The time
asleep does not count for `--stale-seconds` and `--startup-seconds` either, and an Editor that did not get over a sleep while it was
starting is launched again.

A mutant can also leave a test waiting on the main thread for something that only the main thread can do. `Assert.ThrowsAsync`,
for example, waits for the task there, and without the exception the task goes on until its first `await` and needs the main
thread for the rest. The Editor would freeze for good. So a test that waits for longer than `--run-seconds` allows is woken with
a `ThreadInterruptedException`, and the run goes on in the same Editor. This only works when `--run-seconds` is below
`--stale-seconds`, and not while the test waits for a `lock` or in native code. The watchdog stops the Editor then.

Ctrl+C, or `kill` on the launcher, stops a run together with its Editor. Once the target is mutated, the run can go on
later: `resume` keeps what has been found so far, and until then the files stay mutated. `restore` puts them back
instead. `kill -9` leaves the Editor running, so end that one too. If a run was cut off without restoring the files, the
Editor logs an error with the restore command the next time you open the project.

| Exit code | Meaning |
|---|---|
| 0 | Finished. Also after `--prepare-only`, when `--since` or `--only-missed` leaves no mutant to run, or when `restore` had nothing to do. |
| 2 | Three Editor launches in a row made no progress. The files were restored. |
| 3 | The launcher could not be built with the Unity in use, for example because `--unity` is not a Unity binary. |
| 4 | A fatal error stopped the run or the dry run, for example an option value the Editor rejects (`--guard-seconds 0`, `--run-seconds abc`, an empty name in `--tests`, a `--test-filter` that is not a regular expression), a test assembly that does not exist, a `--test-filter` no test matches, a `--since` revision git does not know, an `--exclude` or an `--exclude-code` that is not a regular expression or that nothing in the targets matches, an `--only-missed` report of a run that left mutants out, or more than half of the tests failing without mutants. The launcher prints the Editor's reason. The files were restored. |
| 6 | The Editor did not start the run or the dry run, for example because the project does not compile. When the Editor crashed or mutants have already run, this is only after three tries in a row. It prints the path of the Editor's log. The files were restored. |
| 7 | The files could not be restored, for example because someone changed a mutated file. `Library/UniMutation/session/` is kept; fix the cause and run `restore`. The launcher also prints why the run stopped, or the path of the Editor's log. |
| 8 | `run` or `check` found an unfinished session (use `resume` or `restore`), or `resume` found none. |
| 64 | The launcher rejected the arguments: an unknown option, an option without a value, a missing required option, a watchdog number option (`--stale-seconds`, `--memory-limit-mb`, `--startup-seconds`) that is not a whole number of at least 1, an empty `--mutators`, `--since`, `--only-missed`, `--exclude`, `--exclude-code` or `--test-filter`, two of `--find-useless-tests`, `--since` and `--only-missed` together, an `--only-missed` folder without an `outcomes.tsv`, a project folder that does not exist, or an output folder that is not empty. Also when the Unity of the project's version is not where Unity Hub installs it and `--unity` is missing, and when the project asks for another version of UniMutation that Unity has not installed yet. Option values are checked later by the Editor, which ends with 4. |
| 130 | The run or the dry run was stopped with Ctrl+C or `kill`. When the run can go on, the files are still mutated, and the launcher prints the commands to go on or to put them back. Otherwise the files are as they were. |

### Mutate several assemblies

When the tests of one assembly test several others, name all of those in `--target`, separated by commas:

```sh
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target Game.Core,Game.Shop,Game.Inventory --tests Game.Tests --find-useless-tests
```

- The run goes through the mutants of all of them, and there is one report. The tests run only once without a mutant, so it
  takes less time than a run for each.
- A test counts as detecting no mutant only when it detects none in any of the targets. That is what you need to look for
  [useless tests](#find-useless-tests): in a run on `Game.Core` alone, the tests of `Game.Shop` have nothing to detect.
- A target without a mutant to run is left as it is. The run stops only when none of them has one.
- The other options are for all the targets. `--exclude` has to match a file in one of them, and
  `--exclude-code` a statement.

The window mutates one assembly.

### Mutate only what changed

A run on a whole assembly can take hours. `--since <REVISION>` mutates only what differs from the commit where the current
branch left the revision, such as `origin/main`:

- Changes count whether they are committed or not, and so do new files that git does not ignore. What changed only on the
  other branch does not count.
- In a file that changed, only the members whose code changed run with mutants, such as a method, a constructor or a
  property, each as a whole. Comments, line breaks and the order of the members do not count. The other mutants of the file
  are `Ignored` in the reports.
- `summary.md` tells which lines of such a member changed, as `git diff` has them: a table of hundreds of lines may have one new
  row. For a survivor that is several lines long it names those that changed. Survivors on lines that did not change come last
  and are marked.
- Code that runs only once, such as the initial value of a static field and the methods it calls, cannot run with its
  mutants. `summary.md` lists the lines of such code in the change, right after the score.
- Changed C# files that are in no `--target` get no mutants. `summary.md` lists them in the same place, and `dry-run` prints
  them, so that you can add their assemblies. They can be anywhere in the git repository of a target, also in a folder that Unity
  ignores. Assemblies that are only compiled with tests (`UNITY_INCLUDE_TESTS`) and those of `--tests` are left out. If there are
  more than 20 such files, you see their folders with the number of files in each.
- What a change does to other code does not count. After a change of a constant, for example, the methods that use it do not
  run with mutants unless they changed too.
- The tests still come from all of `--tests`, unless `--test-filter` picks some of them.
- When there is no mutant to run, for example because the branch does not touch the target, the run ends with 0 and an
  empty report. With `--prepare-only` it does so too, and leaves no session, so a `resume` after it ends with 8.
- The files without a mutant to run get no guards either. A mutant that makes one of their loops run forever is stopped by
  `--run-seconds` or the watchdog, which takes longer than in a run on the whole target.
- `git` has to be on the `PATH`, and the target in a git repository with the history back to that commit. If git cannot
  compare, the run stops with 4 and does not mutate the whole target instead.

The window always mutates the whole target.

### Run only what was missed

After a run you add tests for the mutants that it missed. `--only-missed <REPORT_FOLDER>` runs only those again, the ones that
are `Survived` or `NoCoverage` in the `outcomes.tsv` of that folder, to show which of them the tests detect now:

```sh
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --only-missed <PROJECT_ROOT>/Library/UniMutation/reports/<TIME>
```

- Give the same `--target`, `--tests` and `--mutators` as before. The folder can also be that of a run with `--only-missed`,
  so you can go on until nothing is left. It cannot be that of a run with `--find-useless-tests`, which leaves mutants out.
- The code may have changed in between. A mutant is found again by its file and by what it changes, not by its line. When the
  same change can be made in more or fewer places of the file than before, all of them run.
- `summary.md` says how many mutants the earlier run missed, how many of them run again, how many can no longer run, for
  example because `--exclude-code` leaves them out now, and lists those that were not found, because their code has changed or
  this run leaves out their file. A `dry-run` has these under `missed` in its `dry-run.json`.
- The other mutants of the same files are `Ignored` in the reports. There is no score, and no list of tests that detected no
  mutant, since the mutants that they detect do not run.
- A test that no longer detects what it did before is not noticed. Finish with a run without the option.
- When there is no mutant to run, the run ends with 0. It cannot be used with `--since`.

The window has no such option.

### Leave files out

`--exclude <REGEX>` keeps files of the target from being mutated, such as generated code:

```sh
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --exclude '/Generated/|\.g\.cs$'
```

- The regular expression is looked for in the path of a file in the project, such as `Assets/Game/Generated/Ids.cs`, with `/`
  on every OS. Upper and lower case differ.
- Leave out the files that something other than Unity compiles too, such as a tool that shares them with the target. A mutated
  file uses a class that UniMutation adds to the target, so it does not compile elsewhere, and the tests of that tool fail.
- As with `--since`, the files that are not mutated get no guards.

The window has no such option.

### Leave code out

`--exclude-code <REGEX>` keeps statements from being mutated for which you do not want to write tests, such as calls of a
logger:

```sh
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --exclude-code '^(Debug|Logger)\.'
```

- The regular expression is looked for in each statement, such as `Debug.Log("saved " + path);`, as if it were written on one
  line and without comments. `^` stands for the start of the statement. Upper and lower case differ.
- A statement that matches is left out as a whole, with the strings in it. The statements inside it are looked at one by one:
  for an `if`, only `if (Debug.isDebugBuild)` counts.
- Emptying a method or another block is left out only when every statement in the block matches.
- A method written as an expression counts with that expression, such as `Debug.Log("saved")` for `=> Debug.Log("saved");`, and
  a field or a property with an initial value with its whole declaration.
- The mutants that were left out are `Ignored` in the reports, and `summary.md` says how many there are. When nothing in the
  target matches, the run stops with 4.

The window has no such option.

### Run only some of the tests

A run first runs all the tests of the assemblies in `--tests` without a mutant, and records which code each of them runs.
A mutant then runs only with the tests that run its code. Code that runs between the tests of a fixture, such as its
`[OneTimeSetUp]`, can decide the result of any of them, so its mutants run with the whole fixture.

A test that already fails without a mutant is left out, and `summary.md` lists it. Some tests fail only because the target is
mutated, such as one that compares the compiled code with its sources. When more than half of the tests fail, the run stops.

Nothing has to be set for that. `--test-filter <REGEX>` leaves more tests out, such as slow ones that use the target but do
not test it:

```sh
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --test-filter 'Inventory|Shop'
```

- It works like `-testFilter` of Unity's own command line: a regular expression that is looked for in the full name of a
  test, such as `Game.Tests.InventoryTests.Add_FullBag_Fails`. Upper and lower case differ.
- When it matches the name of a fixture, a namespace or a test assembly, all the tests in there run.
- Separate several expressions with `;`. A `!` in front of one leaves its matches out: `'Inventory;!Slow'`.
- Unity's test framework parses the expression again for every test it checks, before and after the tests run without
  mutants. An expression of several thousand characters, such as one that lists about a hundred fixtures by their full
  names, can keep the Editor busy for minutes in a project with thousands of tests, and again in every Editor that the
  run launches. Match fewer, shorter names instead.
- A mutant that only the other tests would detect counts as Survived or NoCoverage, so pick every test of the code you
  mutate.

The window has no such filter.

### Find useless tests

A test that passes however its code is broken protects nothing. `--find-useless-tests` looks for those tests and for
nothing else:

```sh
sh "$UNIMUTATION" run --project <PROJECT_ROOT> \
    --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> --find-useless-tests
```

- Pick the tests that are about the target, with `--tests` and `--test-filter`. A test that only passes through the target on
  its way to something else, such as through a common library, notices hardly any of its mutants. It is tried with 100 of them
  and then listed, which takes long and tells nothing about it.
- The search goes in rounds. In each round every test that is left runs with a mutant of its own: the one that a check of the
  test is most likely to notice for the time it takes, as far as the results so far tell. So one start of the test framework
  tries as many mutants as there are tests left, and a few dozen rounds can be enough where a whole run starts it for each of
  thousands of mutants. With slow tests, a round runs only some of them, and the others come first in the next one.
- A test whose own check fails runs again without the mutant, and then with it once more. If the check fails again, the test
  is not useless and is done. A test that fails now and then does not pass for a useful one that way.
- What another mutant left behind can fail a test before it gets to its checks, such as an error that a background task logs
  only after its own test has ended. The search has most of these errors come between two rounds, where they do no harm. A test
  that has met all its mutants also meets those once more with which it failed without a check of its own. It is only listed
  when none of its checks fails then either.
- A test that did not run because a setup failed, such as a `[SetUp]` or a `[OneTimeSetUp]`, has not detected the mutant. If it
  had, one mutant in a common setup would make every test look useful. This holds for a whole run too, where the mutant still
  counts as Killed. In a search the test meets the mutant once more, because another one can have made the setup fail.
- If a test fails without its mutant too, twice in a row, a mutant has left the Editor in a bad state, such as a wrong value
  in a static field. Several have run by then, and nothing tells for sure which one it was. The mutant of the test that failed
  first is listed as a runtime error, and a new Editor goes on. A test that fails there too, before any mutant has run, cannot
  pass without the other tests and is left out. A test that had to be stopped with a mutant, because it never ended or filled
  the log, also runs again without one, since the cause can be the same.
- `summary.md` lists the tests that are left under "Tests that detected no mutant", with how many mutants they met. Read
  them before you remove them: a test can be right and still meet no mutant that matters to it, for example when the code that
  it is about is in an assembly that is not a target. A test that passed with 100 mutants is not tried with more. The first 50
  are those that its checks are most likely to notice, often in a setup that many tests share, and the others are those that the
  fewest tests reach, which are more likely in the code that the test is about.
- "Tests that did not run with any mutant they reach" are apart, because nothing is known about them. Either a setup failed twice
  with each of their mutants, or those mutants had already been stopped with other tests, or their code runs only once in each
  Editor and had run before. The list is only there when it has any.
- A test that hangs does not get to its checks. So a mutant that has hung most of the tests that met it is only tried with
  tests that have met fewer than 10 others, and a test can be listed without having met it.
- A test without any check still fails when the code it runs throws an exception, logs an error or hangs. Such a failure
  does not end the search for that test. If none of its own checks ever fails, the test is listed in one of two lists, with
  how many of the mutants it failed with were of each kind:
  - "Tests that failed only when a precondition or a whole method was broken" comes first. Its tests failed only with
    mutants in the condition of an assert statement or of an `if` that only throws, or with mutants that empty the whole
    body of a method. Every caller of that code fails with them, so these tests are the first to read. An assert is known by
    its name: a call of a method named `Assert`, such as `Debug.Assert`, or of a method of a class named `Assert`.
  - "Other tests that failed only when the code threw, logged an error or hung" has the rest. Some of them are right: a
    test of a null check, for example, has only to show that the code does not throw.

  A line in either list ends with "the search stopped trying it after 100" when the test reaches more mutants than that. The
  mutant that its check would catch may be among the others, so a line like that says less about the test.

  A whole run has these lists too. An exception that the test itself throws counts as a check, for example from `Single()`
  on a list that the code returned. An error that the test itself logs does not, such as one from `Debug.Assert` in the test.
- In all three lists, the end of a line can speak for the test:
  - "other cases of the test detected mutants": only that case may be one too many. The case `(0, 0, 0)` of a test of an
    addition, for example, passes with a subtraction too.
  - "it may test `<ASSEMBLY>`, which it calls more than any target": that assembly uses a target, so its tests run code of the
    target too, often without a check of what that code does. Add the assembly to `--target`, if it has an assembly definition,
    to see what they notice there.
  - "it loads an asset, which may be what it checks": many tests that load a prefab or a scene check just that. They are right
    as they are, because no mutant changes an asset.

  The tests with one of the last two notes come last in each list. These notes are about what the code of the test and its
  setups calls, so a test without a useful check can get them too.
- The tests that run no code with a mutant in it are listed apart, and a fixture with nothing but such tests has one line.
  They may test another assembly, which you can add to `--target`, or code that has no mutants, such as a constant. The
  code of a setup that several fixtures share, such as a `[SetUpFixture]`, does not count here, because every test would
  run it. Neither does what the Editor runs again and again without any test, such as a handler of `EditorApplication.update`
  or an object that an earlier test has left in the scene, because a mutant there fails whatever test is running at that
  moment. What such a handler runs only while a test waits counts for that test: some libraries go on with an `async` method
  there. A search looks for two seconds at what the Editor does without a test, each time it has started one.
- There is no score, and most mutants are Pending in the other reports. Use a whole run to look for missing tests.
- It cannot be used with `--since` or `--only-missed`: the tests of what is not mutated would look useless.

The window has no such option.

## Use in CI

A run needs a licensed Unity Editor. On GitHub Actions,
[unity-setup](https://github.com/RageAgainstThePixel/unity-setup) installs the Editor and
[activate-unity-license](https://github.com/RageAgainstThePixel/activate-unity-license) activates it. Put the Unity ID
in the repository secrets `UNITY_USERNAME` and `UNITY_PASSWORD`.

```yaml
name: mutation
on: workflow_dispatch
jobs:
  mutation:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: RageAgainstThePixel/unity-setup@v3
        with:
          version-file: ProjectSettings/ProjectVersion.txt
          modules: None
      - uses: RageAgainstThePixel/activate-unity-license@v3
        with:
          license: personal
          username: ${{ secrets.UNITY_USERNAME }}
          password: ${{ secrets.UNITY_PASSWORD }}
      # Opens the project once, so that Unity resolves the packages into Library/PackageCache.
      - run: '"$UNITY_EDITOR_PATH" -batchmode -nographics -quit -projectPath "$PWD" -logFile -'
      - run: |
          sh "$(ls -d Library/PackageCache/io.github.hatayama.unimutation@*)/Tools~/uni-mutation.sh" run \
            --unity "$UNITY_EDITOR_PATH" --project "$PWD" \
            --target <TARGET_ASSEMBLY> --tests <TEST_ASSEMBLY> \
            --output "$PWD/mutation-report" --nographics
      - uses: actions/upload-artifact@v4
        if: always()
        with:
          name: mutation-report
          path: mutation-report/
```

To mutate only what a pull request changes, run on `pull_request`, add `--since "origin/$GITHUB_BASE_REF"` to the run,
and give `actions/checkout` the whole history:

```yaml
      - uses: actions/checkout@v4
        with:
          fetch-depth: 0
```

The Editor's logs in the report folder (`unity-attempt<N>.log`) name the license the Editor used, with only the last
characters hidden. Anyone can download the artifacts of a public repository, so leave the logs out there:

```yaml
          path: |
            mutation-report/
            !mutation-report/unity-attempt*.log
```

With its default settings, activate-unity-license does not return a personal license on GitHub-hosted Linux runners,
because they share one machine identity with Unity.

On a GitHub-hosted Windows runner, install the Visual C++ 2010 runtime before the Editor starts, for example with
`choco install vcredist2010 -y`. Without it, `Unity.exe` stops with "Unity.dll failed to load".

## Output

| File | Contents |
|---|---|
| `mutation-report.html` | The report viewer with the report built in. It opens offline in a browser. |
| `mutation-report.json` | The report in the [mutation-testing-report schema](https://github.com/stryker-mutator/mutation-testing-elements) (version 2). |
| `summary.md` | The counts and the score, what `--since`, `--only-missed`, `--exclude`, `--exclude-code` and `--test-filter` limited the run to, why mutants were ignored, the tests left out because they fail without mutants, the tests that detected no mutant, the tests that failed only when the code threw, logged an error or hung (those that failed only with broken preconditions or emptied methods first; in each of these lists, those that may check an asset or another assembly come last, with a note), the tests that did not run with any mutant they reach, the tests that run no mutated code, the tests that are the only detector of a mutant, the survived mutants, how many mutants of each file no test reaches and on which lines, and the timeouts and errors. With `--since`, it lists the changed code that could not be tested, and the changed files instead of the lists of tests that detected no mutant, failed only in those ways or run no mutated code, since most of those test files that were not mutated. With `--only-missed`, it has neither the score nor these lists, and lists the missed mutants that were not found. |
| `outcomes.tsv` | One row per mutant: where it is, what it changes, and how it ended. |
| `unity-attempt<N>.log`, `watchdog.log` | The Editor's log of each launch, and the watchdog's log. |
| `session/` | The run's state and files, kept for reference. |

## Mutations

`--mutators` picks the kinds by name, separated by commas, for `run` and `dry-run`; the window has a list of them.
Without it a run uses every kind except Math and StringMethod, which are used only when named.

| Kind | Changes | Default |
|---|---|---|
| Arithmetic | `+` ↔ `-`, `*` ↔ `/`, `%` → `*` (string `+` is left alone) | yes |
| Equality | `<` → `>` or `<=`, `>` → `<` or `>=`, `<=` → `>` or `<`, `>=` → `<` or `>`, `==` ↔ `!=`; the same in relational patterns (`is > 5`), and `x is P` ↔ `x is not P` | yes |
| Logical | `&&` ↔ `\|\|`, `^` → `==`; `and` ↔ `or` in patterns | yes |
| Boolean | `true` ↔ `false`, `!x` → `x`, and the condition of an `if` or a `while` → `!(...)` unless it is a `==` or `!=` | yes |
| Bitwise | `&` ↔ `\|`, `<<` ↔ `>>`, `x ^ y` → `~(x ^ y)` | yes |
| Assignment | `+=` ↔ `-=`, `*=` ↔ `/=`, `%=` → `*=`, `&=` → `\|=` or `^=`, `\|=` → `&=` or `^=`, `^=` → `\|=` or `&=`, `<<=` ↔ `>>=`, `??=` → `=` | yes |
| Unary | `-x` ↔ `+x`, `~x` → `x` | yes |
| Update | `x++` ↔ `x--`, `++x` ↔ `--x` | yes |
| String | a string literal → `""`, and `""` → `"Stryker was here!"`; an interpolated string → `$""`; `string.Empty` → `"Stryker was here!"`; `string.IsNullOrEmpty(x)` → `(x != null)` or `(x != "")`, and the same for `IsNullOrWhiteSpace` | yes |
| NullCoalescing | `a ?? b` → `b`; when `b` can be null, also → `a` and `b ?? a` | yes |
| Conditional | `c ? a : b` → `true ? a : b` or `false ? a : b` | yes |
| Checked | `checked(x)` → `x` | yes |
| Linq | `First` ↔ `FirstOrDefault`, `Single` ↔ `SingleOrDefault`, `Last` → `First`, `Any` ↔ `All`, `Skip` ↔ `Take`, `Min` ↔ `Max`, `Sum` → `Max`, `Count` → `Sum`, `OrderBy` ↔ `OrderByDescending`, `Concat` ↔ `Except`, `Union` ↔ `Intersect`, and other pairs | yes |
| Initializer | an array, collection or object initializer → `{}` | yes |
| Statement | removes an expression statement such as a call or `i++;` (not an assignment), or a `return;`, `break;`, `continue;`, `goto`, `throw` or `yield` statement | yes |
| Block | removes the body of a method or a block; a method that returns a value then returns `default` | yes |
| Math | `Math.Floor` ↔ `Math.Ceiling`, `Exp` → `Log`, `Log` → `Exp` or `Pow`, `Sin` → `Sinh`, `Cos` or `Tan`, and the other trigonometric and hyperbolic functions alike | no |
| StringMethod | `ToUpper` ↔ `ToLower`, `StartsWith` ↔ `EndsWith`, `TrimStart` ↔ `TrimEnd`, `PadLeft` ↔ `PadRight`, `IndexOf` ↔ `LastIndexOf`; `Trim()` and `Substring(...)` → `""` | no |

A replacement that does not compile, such as `>>>` in a project on C# 9, is left out of the run and reported as a
compile error.

## Results

Each mutant ends with one of these statuses. The score is
(Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage) × 100.

| Status | Meaning |
|---|---|
| Killed | At least one test failed. When only a few did, and only because an error was logged, the tests run once more with the mutant, and the second result counts: an earlier mutant can have left something behind that logs an error later, such as a task that nobody waits for. |
| Survived | Every test that runs the code passed. A test is missing, or an assertion is too weak. |
| NoCoverage | No test runs the code, so the mutant was not run; it counts as not detected. This includes code that only runs before the first test, while the Editor loads or to list test cases. |
| Timeout | The mutant ran too long: a guard stopped it, the run deadline cancelled it, or the watchdog killed a frozen Editor. Counts as detected. |
| RuntimeError | The run could not be judged: too many log messages, the memory limit (also in a new Editor, where a mutant that ran after others runs again before this is recorded), the Editor exited, a different number of tests ran than without mutants, the test framework stopped before the tests (also when the mutant ran first in a new Editor), or, in a search for useless tests, a test that failed also failed without the mutant afterwards. |
| CompileError | The mutant does not compile, so it never runs. |
| Ignored | The run cannot or need not say anything about the mutant. Most often its code runs only once in each Editor, so switching the mutant on later changes nothing: a static field initializer, a static constructor, a method that only those call, or one whose result is then kept. The first two are known before the run. The others show in it: the tests pass and do not come to the mutated code again, and the other mutants that they did not come to either are then not run. |
| Pending | The mutant did not run. |

`statusReason` in the reports says which of the cases applied:

| Runner outcome | Status | statusReason |
|---|---|---|
| Killed | Killed | `<N> test(s) failed` |
| Survived | Survived | |
| NoCoverage | NoCoverage | `no test runs this code` |
| RunsOnce | Ignored | `evaluated once: the tests did not run this code again with the mutant on` |
| TimeoutGuard | Timeout | `guard: <Loop, Entry, Stack or Wait>` |
| TimeoutRunDeadline | Timeout | `run deadline` |
| TimeoutWatchdog | Timeout | `watchdog: <how the Editor ended>` |
| LogFlood | RuntimeError | `log flood: <detail>` |
| MemoryLimit | RuntimeError | `memory limit: <detail>` |
| Crash | RuntimeError | `editor exited: <detail>` |
| RuntimeError | RuntimeError | the reason |
| (not run, does not compile) | CompileError | the compiler's message |
| (not run, static context) | Ignored | `static context: evaluated once` |
| (not run, left out) | Ignored | `left out by --exclude-code` |
| (not run, not changed) | Ignored | `not changed since the revision`, with `--since` |
| (not run, detected before) | Ignored | `not missed in the earlier report`, with `--only-missed` |
| (not run) | Pending | `not run` |

## Limitations

- EditMode tests only.
- The run from the window has been checked by hand on macOS only; on Windows and Linux it is untested on
  real machines.
- A mutant that leaves a method returning by reference (`ref T`) without a final `return` or
  `throw`, such as an emptied body, is a CompileError: there is no default value to return by
  reference.
- Mutants in code that runs only once in each Editor are Ignored (see above).
- Burst compilation is off in the Editor of a run (`--burst-disable-compilation`), because Burst cannot compile the
  switch that turns a mutant on. Burst jobs run as managed code, so a test that depends on Burst's own behaviour can act
  differently in a run.
- During a run, a file with mutants holds only the code that the target's define symbols keep, without its `#if`,
  `#elif`, `#else`, `#endif`, `#region` and `#endregion` lines, and compiler warnings are off in it, since a target can
  treat them as errors. The file is put back as it was when the run ends, and by `restore`.
- The code that source generators make is not mutated. The mutants are compiled outside Unity with the target's source
  generators and their additional files, but without the options of an analyzer config file. A target that does not
  compile there stops the run, and the message names the generators that could not be loaded or stopped.
- Static state in the code under test or in the tests carries over from one mutant to the next
  within one Editor launch.
- A test whose name is another one after each launch of the Editor, for example with the time in the name of a test case,
  counts as another test after each launch, and can be listed as one that detected nothing.
- A test has to pass without the others. One that only passes after another test has run can fail because that test was
  left out, and the mutant then counts as Killed. With `--find-useless-tests` such a test is left out.

## Development

The worker, which generates the mutants, rewrites and restores the files and writes the reports,
is developed with the .NET 10 SDK in `WorkerTests/`. Unity builds it from `Packages/src/Tools~/Worker/`
when a run starts. The launcher, which the entry scripts build and run, is developed in
`LauncherTests/` and tested against a fake Editor. `test-worker.sh`, `test-launcher.sh` and `test-e2e.sh` need the
.NET 10 SDK. The scripts that take a `<UNITY_VERSION>` use
the Editor that Unity Hub installed for that version on this OS, or take the path of a Unity binary instead. On
Windows, run them in Git Bash.

| Script | What it checks |
|---|---|
| `sh scripts/test-worker.sh` | The worker's tests (`dotnet test`). |
| `sh scripts/build-worker-unity.sh <UNITY_VERSION> <OUT_DIR>` | The worker builds with the C# compiler bundled in that Unity, as a run builds it. |
| `sh scripts/compile-check.sh <UNITY_VERSION> <PROJECT_ROOT>` | The project opens in batchmode without a script compile error. |
| `sh scripts/create-host-project.sh <UNITY_VERSION> <NEW_PROJECT_ROOT>` | Not a check: makes a new project for an Editor that cannot open this repository's Unity 6 project, such as 2022.3, with the package at `Packages/src`, the sample, the Player settings the sample needs, and the Test Framework version the package asks for. Point the other scripts at it, and `UNIMUTATION_E2E_PROJECT` for the E2E tests. |
| `sh scripts/run-editmode-tests.sh <UNITY_VERSION> <PROJECT_ROOT> "<ASSEMBLY>;<ASSEMBLY>" <RESULT_XML>` | EditMode tests in batchmode, such as `UniMutation.Editor.Tests;UniMutation.Sample.Tests`. |
| `sh scripts/test-launcher.sh` | The launcher's tests: every way the watchdog handles an Editor, and the commands, against a fake Editor and a fake worker. |
| `sh scripts/test-e2e.sh <UNITY_VERSION> [<FILTER>]` | Whole runs on `Assets/UniMutationSample` through the entry script: a run of each target compared with its expected table (`expected-outcomes.tsv`, and `expected-outcomes-extended.tsv` with every mutator type), `restore` after a run is killed, and the watchdog's restore when the project does not compile. `<FILTER>` is a `dotnet test --filter`, such as `KillTests`. |

The E2E tests open the project in batchmode, so close the Editor first. They run on this repository
unless `UNIMUTATION_E2E_PROJECT` names another copy of it, and `UNIMUTATION_E2E_NOGRAPHICS=1` adds
`--nographics` for Linux machines without a display.

CI runs three workflows on Ubuntu and Windows:

| Workflow | What it checks |
|---|---|
| `dotnet` | The worker's and the launcher's tests. |
| `unity-bootstrap` | Unity 2022.3, 6000.0 and 6000.3 are installed without a license, and the entry scripts build and run the launcher with each of them. |
| `unity` | The EditMode tests and the E2E tests in a licensed Editor: 6000.0 on every pull request, and 6000.3 and 2022.3 too on pull requests into `main` and on manual runs. The 2022.3 jobs test a project made by `create-host-project.sh`. It needs the secrets `UNITY_USERNAME` and `UNITY_PASSWORD` (a Unity ID with a personal license), and is skipped without them. |

## License

Apache-2.0. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
