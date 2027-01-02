# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this package adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- With `--since`, `summary.md` says which of the lines with missed or untested code changed. All the code of a changed member
  counts, so one new row in a static table used to read as if all of the table had changed. Survivors on lines that did not
  change come last, with a mark.
- More than 20 changed files that are in no `--target` are counted by folder, in `summary.md` and in `dry-run`. Of a long list
  only the first names were shown, which could all be tests while the code was among the rest.

## [0.10.0] - 2027-01-02

### Added

- With `--since`, `summary.md` lists the changed C# files that are in no `--target`, and `dry-run` prints them. Nothing told
  before that a run had left them out. The files of test assemblies are not listed.

### Changed

- `summary.md` shows at most 200 characters of the code of a mutant, and at most 20 mutants for a test that is their only
  detector. A mutant that empties a long method filled the file with the whole method. `outcomes.tsv` still has all of the
  code, and `mutation-report.json` all of the mutants.
- Once the tests have passed without coming to the code of a mutant again, the other mutants that they did not come to are
  not run. A static table that is set from a method with many mutants took a run for each of them.

### Fixed

- Mutants in code that runs only once, such as a method that the initial value of a static field calls, are `Ignored` and no
  longer `Survived`, when the tests pass without coming to that code again. They read as if tests were missing. With `--since`,
  `summary.md` lists the changed lines of such code as code that could not be tested.
- `--find-useless-tests` no longer names a test as useless because the code behind the value that it checks runs only once.

## [0.9.0] - 2027-01-01

### Added

- `--help` explains all the commands and options. It works without `--unity` and `--project`.
- `--unity` can be left out. The scripts then use the Editor of the project's version, where Unity Hub installs it.

### Changed

- `run`, `dry-run` and `check` are refused with 64 when the project asks for another version of UniMutation that Unity has not
  installed yet. The script of the old version used to run then, and Unity installed the new one in the middle of it.
- Usage errors name the version of UniMutation.
- The log says that the first launch of Unity has prepared the mutated sources. It used to say that the attempt ended with code 5,
  which read as a failure.
- `summary.md` says why mutants were ignored. With `--since`, it also lists the lines of the changed code that could not be
  tested because it runs only once, such as the initial value of a static field. Such a change used to look as if nothing was
  wrong with its tests.
- `summary.md` names the lines of the code that no test runs, and not only the files.
- With `--since` and `--exclude-code`, static code that did not change or was left out is `Ignored` for that reason, and no
  longer for being static.

### Fixed

- An unknown option at the end of the command line is reported as unknown, and no longer as one that needs a value.

## [0.8.0] - 2026-12-31

### Added

- `--only-missed <REPORT_FOLDER>` runs only the mutants that no test detected in an earlier run, to show whether new tests detect
  them. It finds them again when the code around them has changed, and lists those it does not find.
- `--exclude-code <REGEX>` leaves out the statements that match, such as calls of a logger, for which no tests are wanted.

### Changed

- `--since` runs only the mutants of the methods and other members whose code changed, not those of the whole changed file. The
  other mutants of the file are `Ignored`.

### Fixed

- A local function written as an expression that assigns, such as `void Note(bool value) => seen |= value;`, or that declares a
  variable, such as `out int number`, no longer stops the run with "does not read back as the mutated code".
- The assignments in a lambda that returns nothing, such as `Changed += () => count += 1;`, are tested. Their mutants were
  written with a `return` and all ended as `CompileError`.

## [0.7.0] - 2026-12-30

### Changed

- `--find-useless-tests` takes a fraction of the time. Each test that is left now has a mutant of its own in every run of the
  test framework, where one mutant after another used to run with all of them, so most of the time went to starting the
  framework. A mutant is on while its test runs, or for the whole fixture when the one-time setup of the fixture runs it.
- `--find-useless-tests` takes a test for a useful one only after its check has failed with the same mutant twice and the test
  has passed without the mutant in between. Until now this was tried for only one of the tests that failed, so another one
  that fails now and then could pass for a useful one.
- With `--find-useless-tests`, `--run-seconds` holds for each test and no longer for all the tests of a mutant together.
- The tests of a mutant start sooner, above all when the project has many tests. The test framework listed all the tests of the
  project again for every mutant, and compared each of them with the names of the tests that the mutant needs. It is now given a
  list with only the tests to run.
- A mutant no longer takes longer the more of them a run has. Before and after every mutant the Editor saved the whole run, with
  all the mutants and all the results so far. Now it saves how far the run is and the new result.
- When a mutant leaves the Editor in a bad state, a search for useless tests can no longer tell for sure which one it was. It
  lists the mutant of the test that failed first.
- In the lists of `summary.md` with the tests that detected no mutant or failed only when the code threw, those that may check
  something other than the target come last and say so. A test that loads an asset, such as a prefab or a scene, may check that,
  and no mutant changes it. A test that calls more of another assembly than of any target may be about that one, if it uses a
  target: the line names the assembly, so that you can add it to `--target`. When other cases of the same test detected mutants,
  the line says so, because then only that case may be one too many.
- A test that did not run with any of the mutants it reaches is no longer listed as one that detected no mutant. A setup had
  failed with each of them, or they had been stopped with other tests, so nothing was known about it. `summary.md` lists such
  tests apart.
- A run keeps macOS and Windows from going to sleep by themselves because nobody uses the computer. Closing a laptop still sends it
  to sleep.
- The list of the tests that run no mutated code in `summary.md` has one line for a fixture with nothing but such tests. It had
  a line for every test, which made it longer than all the other lists when a run had more tests than those of the target.

### Fixed

- When the Editor stops answering or crashes while the tests run without mutants, the message names the test that had started
  last. The run cannot go on without that test's result, and until now nothing told which test to make faster or to leave out
  with `--test-filter`.
- A run no longer stops when the tests run out of memory without mutants in its first Editor. That Editor has also imported and
  compiled the mutated code, and the memory of that stays in it, so the tests run again in a new one. Only when that one runs
  out of memory too do the tests need a higher `--memory-limit-mb`. A mutant that runs out of memory in the first Editor also
  runs again before it is recorded as `MemoryLimit`.
- A test that only passes after another test no longer makes a search for useless tests start one Editor after another. One that
  fails in a new Editor before any mutant has run is left out.
- A search for useless tests no longer takes code for a test's own that runs without any test, such as the `Update` of an
  `[ExecuteAlways]` component that an earlier test has left in the scene. Tests that have nothing to do with the target met the
  mutants of that code, and were listed as tests that detected no mutant.
- A search for useless tests counts the rest of an `async` method for the test that waits for it, also when a library or the
  project goes on with it in a handler of `EditorApplication.update`. Until now nothing that such a handler ran counted for a
  test. So the test did not meet the mutants behind the `await`, and could be listed as one that detected no mutant or runs no
  mutated code. What another thread ran for a test at that moment was lost too, so the lists could differ from run to run.
- A search for useless tests no longer lists a test because of what another mutant left behind, such as an error that a
  background task logs only after its own test has ended. That error could fail the test before it got to its checks, or stop
  every test of a fixture in the one-time setup, and the test never met its mutant again. Now a test meets a mutant once more when
  a setup failed with it, and a test that has met all its mutants meets those once more with which it failed without a check.
- An error of that kind no longer makes a search for useless tests start a new Editor, nor record a mutant as a runtime error that
  has nothing to do with it. It does so only when the tests that failed without a mutant fail again when they run once more. The
  search also has most of these errors come between two rounds, while no test runs.
- A mutant no longer counts as killed because of an error that an earlier one left behind, such as one that a background task logs
  only after its own test has ended. When only a few tests failed with a mutant, and only because an error was logged, its tests run
  once more, and the second result counts. Such an error could also stop the test framework, and a new Editor had to go on. That
  happens less often now, because a run has many of these errors come between two mutants.
- A run no longer ends when Unity crashes before the run has started. The launcher starts Unity again, and gives up after three
  crashes in a row. `dry-run` does the same, and it also waits for a moment when another Editor still has the project open, as
  one does that is just closing. When it gives up, it tells the exit code of Unity.
- When Unity crashes while the mutants are made, they are no longer written into the project after the run has ended. The worker
  that makes them outlives the Editor, and nothing put the files back.
- `summary.md` no longer says that a test passed with more mutants than it reaches, such as "3 of the 2 mutants it reaches". That
  happened when a run needed more than one Editor and the test reached fewer mutants in the last one. One that reached none there
  was even listed under "Tests that run no mutated code".
- `kill` on the launcher stops the Editor of the run or the dry run too. The Editor used to go on without the watchdog that
  limits its memory and notices when it is stuck. After `kill` and after Ctrl+C, the launcher now prints the commands to go on
  with the run or to put the files back, and it ends with 130.
- `resume` runs the mutant again that was running when the run was stopped, and no longer records it as a crash.
- A mutant that leaves a test waiting on the main thread no longer freezes the Editor. `Assert.ThrowsAsync` does that when the
  exception does not come and the task needs the main thread to go on. The watchdog had to stop the Editor and start a new one
  for each of these mutants. Now the test is woken when it has waited for longer than `--run-seconds` allows, and the run goes
  on.
- A mutant that leaves an async test waiting for good counts as a timeout, and so as detected, also when a handler of the Editor's
  update runs mutated code. The guard throws there in every update once the test has run for too long, and Unity logs each
  exception. The run took that for a test that floods the log, which is a `RuntimeError` and does not count as detected.
- A test that keeps the main thread busy for longer than `--stale-seconds` no longer ends the run before the first mutant. The
  watchdog took the Editor for a frozen one. Now it waits half again as long as the running test took without mutants on top,
  and ten minutes on top while the tests run without mutants, which a very long `--test-filter` can need too. So such a test
  also does not make its mutants look detected.
- A one-time setup that takes longer than `--run-seconds` no longer makes the mutants of its fixture time out. Its time counted
  for the tests, so those mutants looked detected when no test had failed. What runs between two tests now has a limit of its
  own, which goes by the longest such time without mutants.
- When one test uses up the time that the tests of a mutant have together, the test that starts right after it no longer counts as
  the one that detected the mutant.
- A run gets over a sleep of the computer, as when you close a laptop. The watchdog took the Editor for a frozen one afterwards and
  stopped it, and the mutant that was running counted as a timeout, and so as detected. The time asleep no longer counts for
  `--stale-seconds` and `--startup-seconds`, and what was running runs again, because its tests can seem to hang or fail for that
  reason alone. A run also ended when Unity did not get over a sleep while it was starting. Now it is launched again.

## [0.6.0] - 2026-12-24

### Added

- A target whose code uses source generators can be mutated. The worker runs the generators that Unity hands to the
  compiler, those of the target's response file included; until now such a target stopped the run with "do not
  compile". The code they make is not mutated.

### Changed

- `--find-useless-tests` tries a test that passed with 50 mutants next with those that the fewest tests reach. A test that
  shares a large setup with others used to spend all its 100 tries on that setup, and was listed without having met a
  mutant in the code that it checks.

### Fixed

- The target is compiled with the language version and the unsafe option of its response file (`csc.rsp`), the one
  beside its asmdef or else the one in `Assets`, as Unity does. A target that raised the language version there, for
  example to use record structs, stopped the run with "do not compile".
- A target that treats warnings as errors (`-warnaserror` in its response file) no longer stops the run with "Scripts have
  compiler errors". Mutated code can earn warnings that the original does not, for example about null with
  `-nullable:enable`, so warnings are off in the files with mutants during a run.
- An Editor that hangs or fails while it starts no longer ends a run that already has results. The launcher starts it
  again, and gives up only after three times in a row.
- A run no longer ends with "CancelTestRun kept returning false" when something that a mutant left behind, such as a task
  that throws later, stops the test framework before the tests of the next mutant. That mutant runs again in a new
  Editor. One that stops the framework on its own is recorded as `RuntimeError`.
- The Editor's import workers, which build its search index, no longer push a run over the memory limit before its first
  mutant: a run keeps their number as low as Unity allows.
- A property written as an expression that assigns, such as `Items => items ??= Load()`, no longer stops the run with
  "does not read back as the mutated code".

## [0.5.4] - 2026-12-14

### Fixed

- A mutant that the Editor ran out of memory on after other mutants runs again in a new Editor before it is recorded as
  `MemoryLimit`. The Editor's memory grows from one mutant to the next, so a long run gave `MemoryLimit` to whichever
  mutant was running when the limit was crossed, also one that leaves the tests passing.

## [0.5.3] - 2026-12-11

### Changed

- `--find-useless-tests` tells when it stopped trying a test that failed only when the code threw, logged an error or hung,
  while the test still reached other mutants: the line ends with "the search stopped trying it after 100". The mutant that
  the test's check would catch may be among those, so such a test is not one that met all its mutants.

### Fixed

- When the watchdog stops the tests that run without mutants for a stale heartbeat or for their memory, the reason now
  names the option that gives them more: `--stale-seconds` or `--memory-limit-mb`. A long `--test-filter` can keep the
  Editor from answering for minutes before the first test, as Unity's test framework parses it again for every test it
  checks, and the run then stopped every time with only `baseline did not finish: code=137 reason=stale`.

## [0.5.2] - 2026-12-10

### Fixed

- `--find-useless-tests` no longer gives a test the code that the project runs from the Editor's tick, an internal event
  that Unity raises apart from the update, for example after a `SignalTick`. It already set the update's handlers apart.
  A project with such a handler had every test reach that code, so the tests that run none of the mutated code were
  listed among those that detected no mutant, and a mutant there that hung the Editor counted for whatever test was
  running.
- `--find-useless-tests` also sets apart the handlers that the project adds again while the tests run. Unity runs a
  handler that is added again behind the others, where it gave its code to every test after that. The code that a test
  runs through such a handler, such as the continuation of an `await` that the project's own dispatcher resumes, now
  counts for no test either, as it already did for a handler of the update.

## [0.5.1] - 2026-12-09

### Changed

- The timeouts and runtime errors in `summary.md` start with the file, line and kind of each mutant, like the survived mutants.
  The mutant's number alone came first and read like a count.

### Fixed

- A test suite that takes longer than `--run-seconds` without mutants no longer stops the run before the first mutant. The
  run without mutants has no time limit now, and the tests of a mutant may take half again as long as they took without
  mutants, with `--run-seconds` on top. Before, every project whose tests took more than 20 seconds had to raise
  `--run-seconds`, which then gave a mutant of a few fast tests as long as the whole suite.

## [0.5.0] - 2026-12-09

### Added

- `--target` takes several assemblies, separated by commas. They are mutated in one run with one report, so
  `--find-useless-tests` no longer takes a test for useless that tests another of them.
- `summary.md` lists the tests that failed only when the code threw an exception, logged an error or hung. They may check
  nothing. The tests that failed only with mutants of a precondition, such as the condition of `Debug.Assert`, or with
  mutants that empty a whole method come first, since those break every caller of the code.

### Changed

- `--find-useless-tests` goes on with a test until one of its own checks fails, so it takes more mutants than before.
- `--log-limit` is for each test instead of all the tests of a mutant together. A big test suite no longer needs a limit so high
  that a mutant can log for minutes before it is stopped.
- `--find-useless-tests` puts off mutants that are like those it had to stop, such as ones that hang.
- With `--test-filter`, a mutant that needs all the matching tests starts faster in a project with many tests.

### Fixed

- `--memory-limit-mb` also counts the processes that the Editor started, and the memory that the system has compressed or swapped
  out. A mutant could fill the machine's memory while the Editor stayed under the limit.
- A test that takes longer than `--guard-seconds` without mutants no longer makes the mutants it passes time out, which counted
  them as detected. The time it takes without mutants now comes on top. The same holds for the time between the tests, in which
  fixtures are set up.
- `resume` goes on with a run that was stopped, as by Ctrl+C, while it tested the code without mutants. It ended with a fatal
  error before.

## [0.4.0] - 2026-12-08

### Added

- `--find-useless-tests` for `run`, to look only for tests that never fail. A test that has failed once does not run again,
  and a test is tried with 100 mutants at most, so it takes far fewer test runs than a whole run. Code that belongs to no test
  is left out: the setups that several fixtures share, and the handlers of `EditorApplication.update`.
- `--exclude <REGEX>` keeps files of the target from being mutated, such as generated code or files that another tool compiles
  too.
- `summary.md` says with how many mutants a test that detected none of them passed, and lists the code that no test runs and
  the tests that run no mutated code.

### Changed

- Each mutant runs only with the tests that run its code. A mutant that no test runs is reported as NoCoverage without a test
  run, and counts against the score as before.
- A test that fails without mutants no longer stops the run. It is left out and listed in `summary.md`. The run still stops
  when more than half of the tests fail.

### Fixed

- Memory no longer grows by megabytes with every mutant, which made long runs slower and slower.
- A test that did not run because a setup failed no longer counts as having detected the mutant. One mutant in a common setup
  hid every useless test behind it. The mutant still counts as Killed.
- A handler of `EditorApplication.update` that a mutant or a guard made throw no longer stops the tests. The Editor looked
  frozen, so it was killed and launched again.

## [0.3.0] - 2026-12-07

### Added

- `--test-filter <REGEX>` for `run`, to run only the tests whose names match against each mutant.

## [0.2.0] - 2026-12-07

### Added

- `--since <REVISION>` for `run` and `dry-run`, to mutate only the files of the target that changed since a git revision.

## [0.1.1] - 2026-12-07

### Fixed

- A run no longer stops before the first mutant when the target has a static property with an initializer, such as
  `static int[] P { get; } = Array.Empty<int>();`.

## [0.1.0] - 2026-12-06

### Added

- Mutation testing of an assembly against its EditMode tests, in a Unity Editor that runs in batchmode.
- Entry scripts and a launcher for macOS, Linux and Windows, with a watchdog that relaunches a frozen or crashed Editor.
- 18 kinds of mutation, chosen with `--mutators`.
- An Editor window that keeps the settings, lists the mutants, and starts a run.
- Reports in HTML, JSON (mutation-testing-report schema) and Markdown, and a table of every mutant.
- `resume` to continue a run that stopped, and `restore` to put back the files of a run that could not.
- Support for Unity 2022.3 and later, with the Test Framework package 1.4.6 or later.

[0.10.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.10.0
[0.9.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.9.0
[0.8.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.8.0
[0.7.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.7.0
[0.6.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.6.0
[0.5.4]: https://github.com/hatayama/UniMutation/releases/tag/v0.5.4
[0.5.3]: https://github.com/hatayama/UniMutation/releases/tag/v0.5.3
[0.5.2]: https://github.com/hatayama/UniMutation/releases/tag/v0.5.2
[0.5.1]: https://github.com/hatayama/UniMutation/releases/tag/v0.5.1
[0.5.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.5.0
[0.4.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.4.0
[0.3.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.3.0
[0.2.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.2.0
[0.1.1]: https://github.com/hatayama/UniMutation/releases/tag/v0.1.1
[0.1.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.1.0
