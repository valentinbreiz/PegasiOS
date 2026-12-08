// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;
using Aura.UI.Skin;

namespace PegasiOS.Shell.Controls;

/// <summary>Which glyph of the skin a button of the navigation bar shows.</summary>
internal enum NavigationGlyph
{
    /// <summary>An arrow head pointing left.</summary>
    Back,

    /// <summary>A short horizontal pill.</summary>
    Home
}

/// <summary>
/// A button of the navigation bar: a glyph of the shell's skin instead of a text, on the bar's
/// own color.
/// </summary>
internal sealed class NavigationButton : TouchButton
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

    public NavigationButton(NavigationGlyph glyph, int x, int y, int width, int height)
        : base(null, x, y, width, height, null, "button.navigation.pressed")
    {
        string name = glyph == NavigationGlyph.Home ? "button.navigation.home" : "button.navigation.back";
        _glyph = ShellSkin.GetFrame(name);
        _disabledGlyph = ShellSkin.GetFrame($"{name}.disabled");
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
