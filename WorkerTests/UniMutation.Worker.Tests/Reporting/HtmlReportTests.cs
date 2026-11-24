using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class HtmlReportTests
    {
        // SHA-256 of mutation-testing-elements 3.9.0's dist/mutation-test-elements.js, as vendored. Update it only
        // together with the file, following Packages/src/Tools~/Worker/Reporting/Viewer/README.md.
        private const string ViewerSha256 = "751fb010242b0b44e32d84fe7fe0b9ff1da182823b94f59f5c52b001fcfc163b";

        // The release the hash above belongs to. Updated with the hash, so a new viewer whose notices were not rebuilt
        // fails Notices_NameThePinnedViewer.
        private const string ViewerVersion = "3.9.0";

        private const string Json = "{\"source\":\"var s = \\\"</script><!-- <b>\\\";\"}";

        /// <summary>
        /// The viewer embedded in the worker is the reviewed release, byte for byte, so a changed bundle cannot slip
        /// into the reports without the recorded hash being updated on purpose.
        /// </summary>
        [TestMethod]
        public void Viewer_IsThePinnedRelease()
        {
            ContentHash.Sha256Hex(ViewerBytes()).ShouldBe(ViewerSha256);
        }

        /// <summary>
        /// The page carries the viewer inline and refers to nothing on the network, and its only script elements are
        /// its own two, so the viewer cannot end or open a script element.
        /// </summary>
        [TestMethod]
        public void Build_InlinesTheViewer()
        {
            string viewer = Encoding.UTF8.GetString(ViewerBytes());

            string html = HtmlReport.Build(Json);

            html.ShouldContain("<script>" + viewer + "</script>");
            // The notices name the upstream projects by URL; nothing else on the page may.
            html.Replace(viewer, "").Replace(Notices(), "").ShouldNotContain("http");
            CountOf(html, "<script").ShouldBe(2);
            CountOf(html, "<script>").ShouldBe(2);
            CountOf(html, "</script>").ShouldBe(2);
            html.ShouldContain("<mutation-test-report-app title-postfix=\"UniMutation\" theme=\"dark\"></mutation-test-report-app>");
        }

        /// <summary>
        /// The third-party notices go into an HTML comment, so they must not contain anything that ends or nests the
        /// comment, or that opens a script.
        /// </summary>
        [TestMethod]
        public void Notices_CannotEndTheComment()
        {
            string notices = Notices();

            notices.ShouldNotContain("<!--");
            notices.ShouldNotContain("-->");
            notices.ShouldNotContain("--!>");
            notices.ToLowerInvariant().ShouldNotContain("<script");
        }

        /// <summary>
        /// The notices describe the viewer version that is embedded, so updating the viewer and its pinned version
        /// without rebuilding the notices fails here.
        /// </summary>
        [TestMethod]
        public void Notices_NameThePinnedViewer()
        {
            Notices().ShouldContain("mutation-testing-elements " + ViewerVersion);
        }

        /// <summary>
        /// Every report carries the viewer's third-party notices in a comment ahead of the page, because handing a
        /// report to someone hands them a copy of the viewer as well.
        /// </summary>
        [TestMethod]
        public void Build_PutsTheNoticesInACommentBeforeThePage()
        {
            string html = HtmlReport.Build(Json);

            html.ShouldStartWith("<!DOCTYPE html>\n<!--\n" + Notices() + "\n-->\n<html>");
        }

        /// <summary>
        /// Source text containing "&lt;/script&gt;" or "&lt;!--" cannot end or confuse the page's script: the embedded
        /// report has no '&lt;' at all, and it still reads back as the same JSON.
        /// </summary>
        [TestMethod]
        public void Build_SourceWithScriptEndTag_StaysInsideTheScript()
        {
            string html = HtmlReport.Build(Json);

            string embedded = html.Substring(html.LastIndexOf(".report = ") + ".report = ".Length);
            embedded = embedded.Substring(0, embedded.IndexOf(";</script>"));
            embedded.ShouldNotContain("<");
            using JsonDocument document = JsonDocument.Parse(embedded);
            document.RootElement.GetProperty("source").GetString().ShouldBe("var s = \"</script><!-- <b>\";");
        }

        private static byte[] ViewerBytes()
        {
            return ResourceBytes(HtmlReport.ViewerResourceName);
        }

        private static string Notices()
        {
            return Encoding.UTF8.GetString(ResourceBytes(HtmlReport.NoticesResourceName));
        }

        private static byte[] ResourceBytes(string name)
        {
            using Stream? stream = typeof(HtmlReport).Assembly.GetManifestResourceStream(name);
            stream.ShouldNotBeNull();
            using MemoryStream copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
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
