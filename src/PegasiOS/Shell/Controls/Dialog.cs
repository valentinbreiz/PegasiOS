// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using Aura.UI;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// A question a screen asks over everything else it shows: a card with a title, a text, a
/// field to type in when it asks for one, and one or two buttons. The second button goes
/// on with what the dialog asks; the first, which every dialog has, leaves it. Either closes
/// the dialog. A <see cref="DialogLayer"/> shows it.
/// </summary>
internal sealed class Dialog : Container
{
    private const int Padding = 32;

    /// <summary>Space between the dialog's parts.</summary>
    private const int Gap = 24;

    /// <summary>Space between the title and the text under it.</summary>
    private const int TextGap = 16;

    private const int ButtonHeight = 88;
    private const int ButtonGap = 16;

    /// <summary>The most lines of text a dialog shows.</summary>
    private const int MaxLines = 10;

    private readonly string _title;
    private readonly QuietButton _cancel;
    private readonly TouchButton? _accept;
    private string _message = string.Empty;
    private List<string> _lines = [];

    /// <summary>The field the dialog has a text typed in, null for a dialog that asks for none.</summary>
    public TextField? Field { get; }

    /// <summary>Called when the dialog is left by either button, before what the button is for.</summary>
    public Action? Closing { get; set; }

    /// <summary>Called once the dialog is closed by the button that goes on, or by Enter in its field.</summary>
    public Action? Accepted { get; set; }

    /// <summary>
    /// What the dialog says under its title, cut into lines as wide as the card. The card
    /// takes the height of its text.
    /// </summary>
    public string Message
    {
        get => _message;
        set
        {
            _message = value;
            _lines = TextLines.Wrap(value, (Width - (Padding * 2)) / Gui.Font.Width, MaxLines);
            Compose();
        }
    }

    /// <param name="width">The card's width.</param>
    /// <param name="accept">What the button that goes on says, null for a dialog that only tells.</param>
    /// <param name="cancel">What the button that leaves the dialog says.</param>
    /// <param name="hasField">Whether the dialog has a field to type in.</param>
    public Dialog(int width, string title, string? accept, string cancel, bool hasField)
        : base(0, 0, width, ButtonHeight, "window.dialog")
    {
        _title = title;

        int inner = width - (Padding * 2);
        if (hasField)
        {
            Field = new TextField(Padding, 0, inner)
            {
                Enter = Accept
            };
            AddChild(Field);
        }

        int buttonWidth = accept is null ? inner : (inner - ButtonGap) / 2;
        _cancel = new QuietButton(cancel, Padding, 0, buttonWidth, ButtonHeight)
        {
            Click = Cancel
        };
        AddChild(_cancel);

        if (accept is not null)
        {
            _accept = new TouchButton(accept, width - Padding - buttonWidth, 0, buttonWidth, ButtonHeight)
            {
                Click = Accept
            };
            AddChild(_accept);
        }

        Compose();
    }

    /// <summary>Leaves the dialog as its first button does: nothing comes of it.</summary>
    public void Cancel()
    {
        Closing?.Invoke();
    }

    /// <summary>Titles and text, over the card.</summary>
    protected override void DrawBackground()
    {
        int fontHeight = Gui.Font.Height;
        DrawString(_title, Gui.Font, Palette.Text, Padding, Padding);

        int top = Padding + fontHeight + TextGap;
        for (int i = 0; i < _lines.Count; i++)
        {
            DrawString(_lines[i], Gui.Font, Palette.DimText, Padding, top + (i * fontHeight));
        }
    }

    /// <summary>Goes on with what the dialog asks. A dialog that only tells has nothing to go on with.</summary>
    private void Accept()
    {
        if (_accept is null)
        {
            return;
        }

        Closing?.Invoke();
        Accepted?.Invoke();
    }

    /// <summary>Places the field and the buttons under the text, and gives the card the height of it all.</summary>
    private void Compose()
    {
        int fontHeight = Gui.Font.Height;
        int bottom = Padding + fontHeight;
        if (_lines.Count > 0)
        {
            bottom += TextGap + (_lines.Count * fontHeight);
        }

        if (Field is not null)
        {
            Field.Y = bottom + Gap;
            bottom = Field.Y + TextField.FieldHeight;
        }

        _cancel.Y = bottom + Gap;
        _accept?.Y = _cancel.Y;

        int height = _cancel.Y + ButtonHeight + Padding;
        if (height != Height)
        {
            SetSize(Width, height);
        }

        MarkDirty();
    }
}
