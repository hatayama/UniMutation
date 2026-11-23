using System.Collections.Generic;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// How a mutant appears in the reports: its Stryker status, why, and which tests detected it.
    /// </summary>
    internal sealed class ReportedStatus
    {
        public ReportedStatus(string status, string statusReason, IReadOnlyList<string> killedBy)
        {
            Status = status;
            StatusReason = statusReason;
            KilledBy = killedBy;
        }

        /// <summary>One of the Stryker report statuses, such as "Killed" or "Survived".</summary>
        public string Status { get; }

        public string StatusReason { get; }

        /// <summary>Full names of the tests credited with detecting the mutant.</summary>
        public IReadOnlyList<string> KilledBy { get; }
    }
}
