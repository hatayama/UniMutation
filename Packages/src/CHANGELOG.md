# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this package adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `--exclude <REGEX>` keeps files of the target from being mutated, such as generated code or files that another tool compiles
  too.

### Changed

- A test that fails without mutants no longer stops the run. It is left out and listed in `summary.md`. The run still stops
  when more than half of the tests fail.
- `--find-useless-tests` no longer runs all the tests at once with a mutant in code that they share, which took as long as the
  whole test suite each time. A step runs as many tests as fit in a small part of that time.
- `--find-useless-tests` leaves out code that belongs to no test: the setups that several fixtures share, and the handlers of
  `EditorApplication.update`. It tries a test with 100 mutants at most, and after a frozen mutant it goes on with only the
  tests that are left.

### Fixed

- `--find-useless-tests` no longer takes tests for useful that fail because an earlier mutant left a wrong value behind, such as
  in a static field. It notices that they also fail without a mutant, and goes on in a new Editor.
- A test that did not run because a setup failed no longer counts as having detected the mutant. One mutant in a common setup
  hid every useless test behind it. The mutant still counts as Killed.
- A handler of `EditorApplication.update` that a mutant or a guard made throw no longer stops the tests. The Editor looked
  frozen, so it was killed and launched again.

## [0.4.0] - 2026-12-08

### Added

- `--find-useless-tests` for `run`, to look only for tests that never fail. A test that has failed once does not run again,
  so it takes far fewer mutants than a whole run.
- `summary.md` says with how many mutants a test that detected none of them passed, and lists the code that no test runs and
  the tests that run no mutated code.

### Changed

- Each mutant runs only with the tests that run its code. A mutant that no test runs is reported as NoCoverage without a test
  run, and counts against the score as before.

### Fixed

- Memory no longer grows by megabytes with every mutant, which made long runs slower and slower.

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

[0.4.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.4.0
[0.3.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.3.0
[0.2.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.2.0
[0.1.1]: https://github.com/hatayama/UniMutation/releases/tag/v0.1.1
[0.1.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.1.0
