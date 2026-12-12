// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;

namespace PegasiOS.Shell;

/// <summary>Cuts a text into the lines a control is wide enough for.</summary>
internal static class TextLines
{
    /// <summary>
    /// The lines of a text, each of that many characters at most. A line ends at a space where
    /// it can, and a word longer than a line is cut. A line break of the text starts a line.
    /// </summary>
    /// <param name="columns">How many characters a line has room for.</param>
    /// <param name="maxLines">The most lines wanted: what is past them is left out.</param>
    public static List<string> Wrap(string text, int columns, int maxLines)
    {
        List<string> lines = [];
        if (columns < 1)
        {
            return lines;
        }

        int start = 0;
        while (lines.Count < maxLines && start < text.Length)
        {
            int length = Math.Min(columns, text.Length - start);
            int end = start + length;
            int lineBreak = text.IndexOf('\n', start, length);
            if (lineBreak >= 0)
            {
                lines.Add(text.Substring(start, lineBreak - start));
                start = lineBreak + 1;
                continue;
            }

            if (end < text.Length && text[end] != ' ' && text[end] != '\n')
            {
                // The line ends inside a word: back to its last space, unless it is one long word.
                int space = text.LastIndexOf(' ', end - 1, length);
                if (space > start)
                {
                    length = space - start;
                }
            }

            lines.Add(text.Substring(start, length));
            start += length;
            while (start < text.Length && text[start] == ' ')
            {
                start++;
            }

            // The break that ended the line is not a line of its own.
            if (start < text.Length && text[start] == '\n')
            {
                start++;
            }
        }

        return lines;
    }
}
