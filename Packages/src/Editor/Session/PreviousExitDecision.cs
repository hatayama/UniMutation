using System;

namespace UniMutation.Editor.Session
{
    /// <summary>What a starting Editor does about the mutant the previous Editor was running.</summary>
    internal enum PreviousExitKind
    {
        /// <summary>
        /// Nothing to record: the previous Editor was not running a mutant, or it was stopped from outside while it ran the
        /// tests without mutants, which every launch runs again.
        /// </summary>
        None,

        /// <summary>Record the mutant with <see cref="PreviousExitDecision.Outcome"/> and move on to the next.</summary>
        Record,

        /// <summary>Record nothing and run the same mutant again.</summary>
        RunAgain,

        /// <summary>Stop the session.</summary>
        Fatal,
    }

    /// <summary>
    /// What to do about the mutant an earlier Editor was running when it ended.
    /// </summary>
    internal sealed class PreviousExitDecision
    {
        public static readonly PreviousExitDecision None = new PreviousExitDecision(PreviousExitKind.None, "", "");

        private PreviousExitDecision(PreviousExitKind kind, string outcome, string detail)
        {
            Kind = kind;
            Outcome = outcome;
            Detail = detail;
        }

        public PreviousExitKind Kind { get; }

        /// <summary>The outcome to record for <see cref="PreviousExitKind.Record"/>, otherwise "".</summary>
        public string Outcome { get; }

        /// <summary>The detail to record with the outcome, the exit that makes the mutant run again, or the reason the session stops.</summary>
        public string Detail { get; }

        public static PreviousExitDecision Record(string outcome, string detail)
        {
            return new PreviousExitDecision(
                PreviousExitKind.Record,
                outcome ?? throw new ArgumentNullException(nameof(outcome)),
                detail ?? throw new ArgumentNullException(nameof(detail)));
        }

        public static PreviousExitDecision RunAgain(string detail)
        {
            return new PreviousExitDecision(PreviousExitKind.RunAgain, "", detail ?? throw new ArgumentNullException(nameof(detail)));
        }

        public static PreviousExitDecision Fatal(string message)
        {
            return new PreviousExitDecision(PreviousExitKind.Fatal, "", message ?? throw new ArgumentNullException(nameof(message)));
        }
    }
}
