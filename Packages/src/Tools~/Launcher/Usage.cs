namespace UniMutation.Launcher
{
    /// <summary>
    /// The launcher's usage, shown with every usage error.
    /// </summary>
    internal static class Usage
    {
        public const string Text =
            "usage:\n"
            + "  uni-mutation run     --unity <Unity binary> --project <dir> --target <a,b> --tests <a,b> [--output <dir>]\n"
            + "                       [--guard-seconds N] [--run-seconds N] [--log-limit N] [--stale-seconds N]\n"
            + "                       [--memory-limit-mb N] [--startup-seconds N] [--mutators <a,b>] [--nographics]\n"
            + "                       [--since <revision> | --only-missed <report dir> | --find-useless-tests]\n"
            + "                       [--exclude <regex>] [--exclude-code <regex>] [--test-filter <regex>] [--prepare-only]\n"
            + "  uni-mutation resume  --unity <Unity binary> --project <dir> [--stale-seconds N] [--memory-limit-mb N]\n"
            + "                       [--startup-seconds N] [--nographics]\n"
            + "  uni-mutation dry-run --unity <Unity binary> --project <dir> --target <a,b> --tests <a,b> [--output <dir>]\n"
            + "                       [--mutators <a,b>] [--since <revision> | --only-missed <report dir>]\n"
            + "                       [--exclude <regex>] [--exclude-code <regex>] [--nographics]\n"
            + "  uni-mutation check   --unity <Unity binary> --project <dir> --target <a,b> --tests <a,b> [--output <dir>]\n"
            + "  uni-mutation restore --unity <Unity binary> --project <dir>\n";
    }
}
