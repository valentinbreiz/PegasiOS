// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;

namespace PegasiOS.Shell;

/// <summary>
/// The colors of the shell's text. The colors of its shapes are in its skin
/// (<see cref="ShellSkin"/>).
/// </summary>
internal static class Palette
{
    public static readonly Color Text = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
    public static readonly Color DimText = Color.FromArgb(0xFF, 0x9F, 0xB0, 0xC8);

    /// <summary>The text of what cannot be used now: the skin's color of what is off.</summary>
    public static readonly Color OffText = Color.FromArgb(0xFF, 0x4A, 0x56, 0x6E);
}
