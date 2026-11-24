using System;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The outcome of one finished test run, with the guard that stopped it and the reason for an error.
    /// </summary>
    internal sealed class OutcomeClassification
    {
        public OutcomeClassification(string outcome, string guardKind, string detail)
        {
            Outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
            GuardKind = guardKind ?? throw new ArgumentNullException(nameof(guardKind));
            Detail = detail ?? throw new ArgumentNullException(nameof(detail));
        }

        /// <summary>One of <see cref="RunnerOutcome"/>.</summary>
        public string Outcome { get; }

        /// <summary>The kind of guard that fired for <see cref="RunnerOutcome.TimeoutGuard"/>, otherwise "".</summary>
        public string GuardKind { get; }

        /// <summary>Why the run is a <see cref="RunnerOutcome.RuntimeError"/>, otherwise "".</summary>
        public string Detail { get; }
    }
}
