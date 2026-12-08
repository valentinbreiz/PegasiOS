// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;
using Aura.UI;
using Aura.UI.Skin;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// A row of a list: a title on the left and, on the right, a value in a dimmer color. A row
/// with a Click lights up under the finger and shows an arrow; a row without one only shows.
/// Rows are stacked on a Card, each drawing the line that separates it from the next.
/// </summary>
internal sealed class ListRow : TouchButton
{
    public const int RowHeight = 80;

    private const int Padding = 20;

    private readonly Frame _arrow;
    private readonly Frame _separator;
    private string _value;

    /// <summary>The text on the right of the row.</summary>
    public string Value
    {
        get => _value;
        set
        {
            if (value != _value)
            {
                _value = value;
                MarkDirty();
            }
        }
    }

    /// <summary>False for the last row of a card, which has no row under it to be separated from.</summary>
    public bool ShowSeparator { get; set; } = true;

    public ListRow(string title, string value, int x, int y, int width)
        : base(title, x, y, width, RowHeight, null, "list.selection")
    {
        _value = value;
        _arrow = ShellSkin.GetFrame("list.arrow");
        _separator = ShellSkin.GetFrame("list.separator");
    }

    public override void Update()
    {
        // A row nobody listens to does not answer the finger.
        if (Click is not null)
        {
            base.Update();
        }
    }

    public override void Draw()
    {
        Clear(Color.Transparent);

        // Nothing at rest, the skin's selection under the finger.
        DrawFrame(Frame, 0, 0, Width, Height);

        int textY = (Height - Gui.Font.Height) / 2;
        DrawString(Text, Gui.Font, Palette.Text, Padding, textY);

        int right = Width - Padding;
        if (Click is not null)
        {
            // The skin places the arrow at the right of the rectangle it is given, at its own
            // size: the frame's right border is the arrow's width.
            DrawFrame(_arrow, 0, 0, right, Height);
            right -= _arrow.RightBorder + Padding;
        }

        DrawString(_value, Gui.Font, Palette.DimText, right - Gui.Font.MeasureString(_value), textY);

        if (ShowSeparator)
        {
            // The skin places the line at the bottom of the rectangle and stretches it across.
            DrawFrame(_separator, Padding, 0, Width - (Padding * 2), Height);
        }
    }
}
