// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using Aura.UI.Skin;
using Aura.UI.Touch;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
using PegasiOS.Settings;

namespace PegasiOS.Shell;

/// <summary>
/// The skin of the shell: the frames the phone's components are drawn with. A frame is a
/// picture, or several that stretch around a middle, cut from one sheet. The sheet and the XML
/// that names the frames are embedded in the kernel, in the skin format of the UI kit, whose
/// ThemeManager reads them; scripts/make-skin.py draws both. The skin has the frames the
/// kit's touch components ask for (<see cref="TouchSkin"/>) and those of the shell's own
/// components, and nothing else. The kit keeps its own skin for its other components.
/// </summary>
internal static class ShellSkin
{
    /// <summary>The skin's name: its XML is Themes/Pegasi.skin.xml, which names its sheet.</summary>
    private const string Name = "Pegasi";

    /// <summary>The picture of how much of each pixel of the sheet is the accent, beside it in Themes/.</summary>
    private const string AccentFile = "PegasiAccent";

    private static ThemeManager? s_theme;

    /// <summary>Paints the sheet in another accent, once the skin took one.</summary>
    private static AccentPainter? s_painter;

    /// <summary>
    /// Reads the skin and gives it to the kit's touch components, with the colors of the phone's
    /// text. A component can be created once it has returned.
    /// </summary>
    public static void Load()
    {
        ThemeManager theme = new();
        theme.Load(
            EmbeddedFiles.ReadText($"Themes/{Name}.skin.xml"),
            contentPath => EmbeddedFiles.ReadBytes($"Themes/{contentPath}.bmp"));
        s_theme = theme;
        TouchSkin.Use(theme, Palette.Text, Palette.DimText, Palette.OffText);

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

    /// <summary>
    /// Paints the skin in an accent. The picture of the accent's shares is read the first time
    /// the skin takes another accent than the one it is drawn in. A component shows the accent
    /// the next time it is drawn.
    /// </summary>
    /// <returns>False when the skin could not be painted: it keeps the accent it had.</returns>
    public static bool UseAccent(Accent accent)
    {
        if (s_painter is null)
        {
            if (ReferenceEquals(accent, Accent.Palette[0]))
            {
                return true;
            }

            try
            {
                // Every frame is a region of the one sheet.
                Image sheet = GetFrame("button.normal").Regions[0].Texture;
                s_painter = new AccentPainter(sheet, new Png(EmbeddedFiles.ReadBytes($"Themes/{AccentFile}.png")));
            }
            catch (Exception ex)
            {
                Log.WriteString("[PegasiOS] accent failed: ");
                Log.WriteString(ex.Message);
                Log.WriteString("\n");
                return false;
            }
        }

        s_painter.Paint(accent);
        return true;
    }
}
