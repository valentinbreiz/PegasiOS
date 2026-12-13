// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using Cosmos.Kernel.System.Graphics;
using PegasiOS.Settings;

namespace PegasiOS.Shell;

/// <summary>
/// Paints the skin's sheet in the accent the user chose. scripts/make-skin.py draws the sheet in
/// the first accent of <see cref="Accent.Palette"/>, and writes beside it a picture of the same
/// size that says how much of each pixel is that accent (its red, 0 to 255) and its pressed
/// color (its green). A pixel's color is a blend of the shapes laid on it, so taking the accent
/// out and the new one in is, on each channel, c + share × (new − old) / 255. A pixel no accent
/// is part of is never touched.
/// <para>
/// Every frame of the skin is a region of that one sheet, which the kit reads each time it
/// draws one: once the sheet is painted, a component shows the new accent the next time it
/// is drawn.
/// </para>
/// </summary>
internal sealed class AccentPainter
{
    private readonly Image _sheet;

    /// <summary>The sheet as the script drew it, in the first accent.</summary>
    private readonly int[] _drawn;

    /// <summary>The share of the two accent colors in each pixel: the accent's in bits 16 to 23, the pressed color's in bits 8 to 15.</summary>
    private readonly int[] _shares;

    private Accent _painted = Accent.Palette[0];

    /// <param name="sheet">The skin's sheet, which the frames of the skin are regions of.</param>
    /// <param name="shares">The picture of the accent's shares, at the sheet's size.</param>
    /// <exception cref="ArgumentException">The two pictures are not of the same size.</exception>
    public AccentPainter(Image sheet, Image shares)
    {
        if (sheet.Width != shares.Width || sheet.Height != shares.Height)
        {
            throw new ArgumentException($"the accent's picture is {shares.Width}x{shares.Height}, the sheet {sheet.Width}x{sheet.Height}.");
        }

        _sheet = sheet;
        _shares = shares.RawData;
        _drawn = new int[sheet.RawData.Length];
        Array.Copy(sheet.RawData, _drawn, _drawn.Length);
    }

    /// <summary>Paints the sheet in that accent. Nothing when it is the one painted already.</summary>
    public void Paint(Accent accent)
    {
        if (ReferenceEquals(accent, _painted))
        {
            return;
        }

        Accent first = Accent.Palette[0];
        int redStep = Channel(accent.Rgb, 16) - Channel(first.Rgb, 16);
        int greenStep = Channel(accent.Rgb, 8) - Channel(first.Rgb, 8);
        int blueStep = Channel(accent.Rgb, 0) - Channel(first.Rgb, 0);
        int pressedRedStep = Channel(accent.PressedRgb, 16) - Channel(first.PressedRgb, 16);
        int pressedGreenStep = Channel(accent.PressedRgb, 8) - Channel(first.PressedRgb, 8);
        int pressedBlueStep = Channel(accent.PressedRgb, 0) - Channel(first.PressedRgb, 0);

        int[] pixels = _sheet.RawData;
        for (int i = 0; i < pixels.Length; i++)
        {
            int shares = _shares[i];
            int share = Channel(shares, 16);
            int pressedShare = Channel(shares, 8);
            if ((share | pressedShare) == 0)
            {
                continue;
            }

            int drawn = _drawn[i];
            int red = Blend(Channel(drawn, 16), (share * redStep) + (pressedShare * pressedRedStep));
            int green = Blend(Channel(drawn, 8), (share * greenStep) + (pressedShare * pressedGreenStep));
            int blue = Blend(Channel(drawn, 0), (share * blueStep) + (pressedShare * pressedBlueStep));
            pixels[i] = (drawn & unchecked((int)0xFF000000)) | (red << 16) | (green << 8) | blue;
        }

        _painted = accent;
    }

    private static int Channel(int color, int shift)
    {
        return (color >> shift) & 0xFF;
    }

    /// <summary>A channel moved by a step counted in 255ths, rounded to the nearest and kept in a byte.</summary>
    private static int Blend(int value, int step)
    {
        int moved = step >= 0 ? (step + 127) / 255 : -((-step + 127) / 255);
        return Math.Clamp(value + moved, 0, 255);
    }
}
