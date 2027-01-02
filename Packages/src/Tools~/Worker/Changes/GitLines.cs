using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis.Text;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Changes
{
    /// <summary>
    /// Turns git's numbers of the lines of a source into those of the compiler, which the mutants have. Git ends a line only at a
    /// line feed, while the compiler also does so at a lone carriage return and at a few other characters.
    /// </summary>
    internal sealed class GitLines
    {
        private readonly TextLineCollection compilerLines;
        private readonly int length;
        // Where each of git's lines starts in the text.
        private readonly List<int> starts = new List<int> { 0 };

        public GitLines(string text)
        {
            compilerLines = Microsoft.CodeAnalysis.Text.SourceText.From(text).Lines;
            length = text.Length;
            for (int feed = text.IndexOf('\n'); feed >= 0; feed = text.IndexOf('\n', feed + 1))
            {
                starts.Add(feed + 1);
            }
        }

        /// <summary>
        /// All the lines. An empty text has one.
        /// </summary>
        public LineRangeRecord All()
        {
            return Range(1, starts.Count);
        }

        /// <summary>
        /// The compiler's lines that the <paramref name="count"/> lines of git from the 1-based <paramref name="start"/> on are in.
        /// </summary>
        public LineRangeRecord Range(int start, int count)
        {
            // Git counts bytes that look like a line feed. In UTF-16 other characters have them, too, so it can know more lines.
            int first = starts[Math.Min(start, starts.Count) - 1];
            int end = start - 1 + count < starts.Count ? starts[start - 1 + count] : length;
            return new LineRangeRecord { Start = NumberAt(first), End = NumberAt(Math.Max(first, end - 1)) };
        }

        private int NumberAt(int position)
        {
            return compilerLines.GetLineFromPosition(position).LineNumber + 1;
        }
    }
}
