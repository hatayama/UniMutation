using System;
using System.IO;
using System.Text;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Wraps the JSON report in a self-contained page that shows it with the Stryker report viewer.
    /// </summary>
    internal static class HtmlReport
    {
        /// <summary>
        /// Name of the resource holding the viewer's browser bundle, embedded in the worker when it is built.
        /// </summary>
        public const string ViewerResourceName = "UniMutation.Worker.Viewer.js";

        /// <summary>
        /// Name of the resource holding the third-party notices of the viewer, embedded in the worker when it is built.
        /// </summary>
        public const string NoticesResourceName = "UniMutation.Worker.ThirdPartyNotices.txt";

        private const string Head = "<!DOCTYPE html>\n<!--\n";

        // The notices come before <html> so that they are the first thing a reader of the file sees; a comment there
        // does not change how the page is shown.
        private const string Html =
            "\n-->\n" +
            "<html><head><meta charset=\"utf-8\"><title>UniMutation report</title>\n" +
            "<script>";

        private const string Body =
            "</script>\n" +
            "</head><body style=\"background:#1e1e1e\">\n" +
            "<mutation-test-report-app title-postfix=\"UniMutation\" theme=\"dark\"></mutation-test-report-app>\n" +
            "<script>document.querySelector('mutation-test-report-app').report = ";

        private const string Tail = ";</script>\n</body></html>\n";

        /// <summary>
        /// Builds the page around <paramref name="json"/>, which is embedded as a script value, with the viewer's
        /// third-party notices in a comment at the top.
        /// </summary>
        /// <exception cref="InvalidOperationException">The worker was built without the viewer or notices resource.</exception>
        public static string Build(string json)
        {
            // In JSON a '<' can only appear inside a string, where \u003c means the same character. Escaping every one
            // keeps source text such as "</script>" or "<!--" from ending or confusing the script element.
            return Head + ReadResource(NoticesResourceName) + Html + ReadResource(ViewerResourceName) + Body +
                json.Replace("<", "\\u003c") + Tail;
        }

        // The viewer is inlined rather than loaded from a CDN, so opening a report runs no code fetched from the
        // network and works offline.
        private static string ReadResource(string name)
        {
            using Stream? stream = typeof(HtmlReport).Assembly.GetManifestResourceStream(name);
            if (stream == null)
            {
                throw new InvalidOperationException("The worker was built without the resource '" + name + "'.");
            }

            using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }
}
