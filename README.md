# UniMutation

Mutation testing for Unity Test Framework (EditMode).

UniMutation plants small faults (mutants) in your production code, runs your tests against each
one, and reports which faults the tests catch and which survive. A survived mutant points at a
missing assertion or a test gap; a test that kills no mutant is a candidate for removal.

## Status

Early development. Not ready for use.

## Requirements

- Unity 6000.0 or later

## License

Apache-2.0. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
