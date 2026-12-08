// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.IO;
using System.Text;

namespace PegasiOS;

/// <summary>
/// The files under Resources/, which PegasiOS.csproj embeds in the kernel. A file is named by
/// its path under that folder, with forward slashes ("Themes/Pegasi.skin.xml").
/// </summary>
internal static class EmbeddedFiles
{
    /// <summary>What PegasiOS.csproj puts before a file's path to name its resource.</summary>
    private const string Prefix = "PegasiOS/";

    /// <summary>Opens a file for reading.</summary>
    /// <exception cref="FileNotFoundException">No file of that path is embedded.</exception>
    public static Stream Open(string path)
    {
        string name = $"{Prefix}{path}";
        return typeof(EmbeddedFiles).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"Embedded file not found: {name}", name);
    }

    /// <summary>The bytes of a file.</summary>
    /// <exception cref="FileNotFoundException">No file of that path is embedded.</exception>
    public static byte[] ReadBytes(string path)
    {
        using Stream stream = Open(path);
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>
    /// The text of a file stored as UTF-8, without the byte order mark an editor may have put
    /// at its start.
    /// </summary>
    /// <exception cref="FileNotFoundException">No file of that path is embedded.</exception>
    public static string ReadText(string path)
    {
        ReadOnlySpan<byte> text = ReadBytes(path);
        ReadOnlySpan<byte> mark = Encoding.UTF8.Preamble;
        if (text.StartsWith(mark))
        {
            text = text[mark.Length..];
        }

        return Encoding.UTF8.GetString(text);
    }
}
