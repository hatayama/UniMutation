# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this package adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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

[0.3.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.3.0
[0.2.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.2.0
[0.1.1]: https://github.com/hatayama/UniMutation/releases/tag/v0.1.1
[0.1.0]: https://github.com/hatayama/UniMutation/releases/tag/v0.1.0
