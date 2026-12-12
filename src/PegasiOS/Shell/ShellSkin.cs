// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using Aura.UI.Skin;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
using Rectangle = System.Drawing.Rectangle;

namespace PegasiOS.Shell;

/// <summary>
/// The skin of the shell: the frames its controls are drawn with. A frame is a picture, or
/// several that stretch around a middle, cut from one sheet. The sheet and the XML that names
/// the frames are embedded in the kernel, in the skin format of the UI kit, whose ThemeManager
/// reads them; scripts/make-skin.py draws both. The kit's own components (the AuraButton and
/// the TextBox of a layout) keep the kit's skin: this one holds what the shell's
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

    /// <summary>
    /// Draws a frame that is one picture in the middle of a rectangle of a canvas, at its own
    /// size and faded: what a control shows of a glyph it cannot be used with now.
    /// </summary>
    /// <param name="opacity">From 0, nothing, to 255, the picture as the skin has it.</param>
    public static void DrawGlyph(Canvas canvas, Frame glyph, int x, int y, int width, int height, byte opacity)
    {
        if (glyph.Regions.Length == 0)
        {
            return;
        }

        Frame.Region region = glyph.Regions[0];
        Aura.UI.Rectangle source = region.SourceRegion;
        if (region.Texture is null || source is null)
        {
            return;
        }

        Rectangle destination = new(x + ((width - source.Width) / 2), y + ((height - source.Height) / 2), source.Width, source.Height);
        canvas.DrawImage(region.Texture, destination, new Rectangle(source.Left, source.Top, source.Width, source.Height), opacity);
    }
}
