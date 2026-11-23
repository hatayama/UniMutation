namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Wraps the JSON report in a page that shows it with the Stryker report viewer, loaded from a CDN.
    /// </summary>
    internal static class HtmlReport
    {
        private const string Head =
            "<!DOCTYPE html>\n" +
            "<html><head><meta charset=\"utf-8\"><title>UniMutation report</title>\n" +
            "<script src=\"https://www.unpkg.com/mutation-testing-elements@3.9.0/dist/mutation-test-elements.js\"></script>\n" +
            "</head><body style=\"background:#1e1e1e\">\n" +
            "<mutation-test-report-app title-postfix=\"UniMutation\" theme=\"dark\"></mutation-test-report-app>\n" +
            "<script>document.querySelector('mutation-test-report-app').report = ";

        private const string Tail = ";</script>\n</body></html>\n";

        /// <summary>
        /// Builds the page around <paramref name="json"/>, which is embedded as a script value.
        /// </summary>
        public static string Build(string json)
        {
            // In JSON a '<' can only appear inside a string, where < means the same character. Escaping every one
            // keeps source text such as "</script>" or "<!--" from ending or confusing the script element.
            return Head + json.Replace("<", "\\u003c") + Tail;
        }
    }
}
