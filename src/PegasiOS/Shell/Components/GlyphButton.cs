// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;
using Aura.UI.Skin;
using Aura.UI.Touch;

namespace PegasiOS.Shell.Components;

/// <summary>
/// A button that shows a glyph of the shell's skin instead of a text, on the color of what holds
/// it: Back and Home on the navigation bar, and a Button of a layout that has an icon.
/// </summary>
internal sealed class GlyphButton : TouchButton
{
    /// <summary>Space between the edge of the button and what lights up under the finger.</summary>
    private const int PressedInset = 8;

    private readonly Frame _glyph;
    private readonly Frame _disabledGlyph;
    private bool _enabled = true;

    /// <summary>A disabled button is dimmed and ignores the finger.</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (value != _enabled)
            {
                _enabled = value;
                MarkDirty();
            }
        }
    }

    /// <param name="glyph">The frame of the skin the button shows.</param>
    /// <param name="disabledGlyph">The frame it shows while it is disabled.</param>
    public GlyphButton(Frame glyph, Frame disabledGlyph, int x, int y, int width, int height)
        : base(null, x, y, width, height, null, "button.glyph.pressed")
    {
        _glyph = glyph;
        _disabledGlyph = disabledGlyph;
    }

    public override void Update()
    {
        if (_enabled)
        {
            base.Update();
        }
    }

    public override void Draw()
    {
        Clear(Color.Transparent);

        // Nothing at rest; under the finger, the skin's frame a little inside the button.
        DrawFrame(Frame, PressedInset, PressedInset, Width - (PressedInset * 2), Height - (PressedInset * 2));

        // The skin places a glyph in the middle of the rectangle it is given, at its own size.
        DrawFrame(_enabled ? _glyph : _disabledGlyph, 0, 0, Width, Height);
    }
}
