using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class HtmlReportTests
    {
        private const string Json = "{\"source\":\"var s = \\\"</script><!-- <b>\\\";\"}";

        /// <summary>
        /// Source text containing "&lt;/script&gt;" or "&lt;!--" cannot end or confuse the page's script: the only
        /// script end tags are the page's own, and the embedded report still reads back as the same JSON.
        /// </summary>
        [TestMethod]
        public void Build_SourceWithScriptEndTag_StaysInsideTheScript()
        {
            string html = HtmlReport.Build(Json);

            CountOf(html, "</script>").ShouldBe(2);
            html.ShouldNotContain("<!--");
            string embedded = html.Substring(html.IndexOf(".report = ") + ".report = ".Length);
            embedded = embedded.Substring(0, embedded.IndexOf(";</script>"));
            using JsonDocument document = JsonDocument.Parse(embedded);
            document.RootElement.GetProperty("source").GetString().ShouldBe("var s = \"</script><!-- <b>\";");
        }

        /// <summary>
        /// The page loads the report viewer and shows it in the dark theme.
        /// </summary>
        [TestMethod]
        public void Build_LoadsTheViewerInDarkTheme()
        {
            string html = HtmlReport.Build(Json);

            html.ShouldContain("<script src=\"https://www.unpkg.com/mutation-testing-elements@3.9.0/dist/mutation-test-elements.js\"></script>");
            html.ShouldContain("<mutation-test-report-app title-postfix=\"UniMutation\" theme=\"dark\"></mutation-test-report-app>");
        }

        private static int CountOf(string text, string value)
        {
            int count = 0;
            for (int index = text.IndexOf(value); index >= 0; index = text.IndexOf(value, index + value.Length))
            {
                count++;
            }

            return count;
        }
    }
}
