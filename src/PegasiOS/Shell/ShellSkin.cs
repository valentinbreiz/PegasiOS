// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using Aura.UI.Skin;
using Cosmos.Kernel.System.Diagnostics;

namespace PegasiOS.Shell;

/// <summary>
/// The skin of the shell: the frames its controls are drawn with. A frame is a picture, or
/// several that stretch around a middle, cut from one sheet. The sheet and the XML that names
/// the frames are embedded in the kernel, in the skin format of the UI kit, whose ThemeManager
/// reads them; scripts/make-skin.py draws both. The kit's own components (the Button and the
/// TextBox of the Controls screen) keep the kit's skin: this one holds what the shell's
/// controls need and nothing else.
/// </summary>
internal static class ShellSkin
{
    /// <summary>The skin's name: its XML is Themes/Pegasi.skin.xml, which names its sheet.</summary>
    private const string Name = "Pegasi";

    private static ThemeManager? s_theme;

    /// <summary>Reads the skin. The shell's controls can be created once it has returned.</summary>
    public static void Load()
    {
        ThemeManager theme = new();
        theme.Load(
            EmbeddedFiles.ReadText($"Themes/{Name}.skin.xml"),
            contentPath => EmbeddedFiles.ReadBytes($"Themes/{contentPath}.bmp"));
        s_theme = theme;

        Log.WriteString("[PegasiOS] skin ");
        Log.WriteString(Name);
        Log.WriteString("\n");
    }

    /// <summary>A frame of the skin, by the name the skin's XML gives it ("button.normal").</summary>
    public static Frame GetFrame(string name)
    {
        ThemeManager theme = s_theme ?? throw new InvalidOperationException("The shell's skin is not loaded.");
        return theme.GetFrame(name);
    }
}
