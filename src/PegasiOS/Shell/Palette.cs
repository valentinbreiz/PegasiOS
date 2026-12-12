// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;

namespace PegasiOS.Shell;

/// <summary>
/// The colors of the phone's text, in the shell's components and in the kit's touch components,
/// which <see cref="ShellSkin"/> gives them to. The colors of the shapes are in the skin.
/// </summary>
internal static class Palette
{
    public static readonly Color Text = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
    public static readonly Color DimText = Color.FromArgb(0xFF, 0x9F, 0xB0, 0xC8);

    /// <summary>The text of what cannot be used now: the skin's color of what is off.</summary>
    public static readonly Color OffText = Color.FromArgb(0xFF, 0x4A, 0x56, 0x6E);
}
