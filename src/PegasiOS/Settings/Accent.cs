// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Drawing;

namespace PegasiOS.Settings;

/// <summary>
/// A color the phone can take as its accent: the color of its buttons, its switches, the
/// pictures of its lists and, when the user wants it, of every tile. The skin is drawn in the
/// first accent of <see cref="Palette"/>, whose two colors scripts/make-skin.py has too, and the
/// shell paints it in another (Shell/AccentPainter.cs).
/// </summary>
internal sealed class Accent
{
    /// <summary>
    /// The accents the phone has, in the order a picker shows them. The first is the phone's
    /// own until the user chooses another. A color's pressed one is 40% of the way to white,
    /// but for the first, whose pressed color is the skin's.
    /// </summary>
    public static readonly Accent[] Palette =
    [
        new("Blue", 0x2F8FE8, 0x7CC4FF),
        new("Teal", 0x1E9FA8, 0x78C5CB),
        new("Green", 0x2EA87E, 0x82CBB2),
        new("Lime", 0x6FA83A, 0xA9CB89),
        new("Amber", 0xD9A21B, 0xE8C776),
        new("Orange", 0xD97A2B, 0xE8AF80),
        new("Red", 0xD25252, 0xE49797),
        new("Pink", 0xD6559A, 0xE699C2),
        new("Purple", 0x8A5CD6, 0xB99DE6),
        new("Slate", 0x5B6B8A, 0x9DA6B9)
    ];

    /// <summary>The accent's name, as a picker and the settings file give it.</summary>
    public string Name { get; }

    /// <summary>Its red, green and blue, a byte each: 0xRRGGBB.</summary>
    public int Rgb { get; }

    /// <summary>The color it lights up to under the finger, as 0xRRGGBB.</summary>
    public int PressedRgb { get; }

    private Accent(string name, int rgb, int pressedRgb)
    {
        Name = name;
        Rgb = rgb;
        PressedRgb = pressedRgb;
    }

    /// <summary>The place of the accent with that name in <see cref="Palette"/>, without regard to case; -1 for none.</summary>
    public static int Find(string name)
    {
        for (int i = 0; i < Palette.Length; i++)
        {
            if (string.Equals(Palette[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The accent as a color to draw with.</summary>
    public Color ToColor()
    {
        return Color.FromArgb(0xFF, (Rgb >> 16) & 0xFF, (Rgb >> 8) & 0xFF, Rgb & 0xFF);
    }
}
