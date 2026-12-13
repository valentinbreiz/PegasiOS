// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;
using Aura.UI;
using Aura.UI.Touch;

namespace PegasiOS.Shell.Components;

/// <summary>
/// An entry of the home screen: an icon, which is a frame of the shell's skin with the first
/// letter of the name over it, and the name under it. A tap opens what it stands for.
/// </summary>
internal sealed class AppTile : TouchButton
{
    public const int TileWidth = 176;
    public const int TileHeight = 196;

    private const int IconSize = 128;
    private const int LetterScale = 2;
    private const int CaptionGap = 12;

    /// <summary>The first letter of the name, drawn on the icon.</summary>
    private readonly string _letter;

    /// <param name="iconFrame">The frame of the skin the icon is drawn with while the tile is at rest.</param>
    public AppTile(string name, string iconFrame, int x, int y)
        : base(name, x, y, TileWidth, TileHeight, iconFrame, "button.tile.pressed")
    {
        _letter = name.Substring(0, 1);
    }

    public override void Draw()
    {
        Clear(Color.Transparent);

        // The tile's frame is its icon's: it covers the icon and not the name under it.
        int iconX = (Width - IconSize) / 2;
        DrawFrame(Frame, iconX, 0, IconSize, IconSize);

        // The letter twice the font's size, in the middle of the icon.
        int letterWidth = TextDrawing.MeasureString(Gui.Font, _letter, LetterScale);
        int letterHeight = Gui.Font.Height * LetterScale;
        TextDrawing.DrawString(GetBuffer(), _letter, Gui.Font, Palette.Text, iconX + ((IconSize - letterWidth) / 2), (IconSize - letterHeight) / 2, LetterScale);

        DrawString(Text, Gui.Font, Palette.Text, (Width - Gui.Font.MeasureString(Text)) / 2, IconSize + CaptionGap);
    }
}
