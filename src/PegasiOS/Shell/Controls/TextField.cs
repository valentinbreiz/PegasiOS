// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Drawing;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Skin;
using Cosmos.Kernel.System.Input;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// One line of text a keyboard types in, for a dialog: the keyboard on the screen, or one on
/// the dock. A character goes after the last one and Backspace takes the last one away. A
/// text longer than the field shows its end.
/// </summary>
internal sealed class TextField : Component
{
    public const int FieldHeight = 72;

    /// <summary>The most characters a field holds.</summary>
    public const int MaxLength = 255;

    private const int Padding = 20;
    private const int CaretWidth = 3;
    private const int CaretGap = 3;

    private readonly Frame _caret;
    private string _text = string.Empty;

    /// <summary>Called when Enter is typed in the field.</summary>
    public Action? Enter { get; set; }

    /// <summary>What the field holds. A text longer than a field holds is cut.</summary>
    public string Text
    {
        get => _text;
        set
        {
            string text = value.Length > MaxLength ? value.Substring(0, MaxLength) : value;
            if (text != _text)
            {
                _text = text;
                MarkDirty();
            }
        }
    }

    public TextField(int x, int y, int width) : base(x, y, width, FieldHeight)
    {
        SetNormalFrame(ShellSkin.GetFrame("input.normal"));
        _caret = ShellSkin.GetFrame("cursor.caret");
    }

    /// <summary>Takes the keys typed since the last pass. A field is updated only while its dialog is open.</summary>
    public override void Update()
    {
        while (KeyboardInput.TryGetKey(out KeyEvent key))
        {
            switch (key.Key)
            {
                case Key.Backspace:
                    if (_text.Length > 0)
                    {
                        Text = _text.Substring(0, _text.Length - 1);
                    }

                    break;
                case Key.Enter:
                case Key.NumEnter:
                    Enter?.Invoke();
                    break;
                default:
                    if (IsTyped(key.KeyChar) && _text.Length < MaxLength)
                    {
                        Text = _text + key.KeyChar;
                    }

                    break;
            }
        }
    }

    public override void Draw()
    {
        Clear(Color.Transparent);
        DrawFrame(Frame, 0, 0, Width, Height);

        // The end of the text, as many characters as the field has room for before the mark.
        int characterWidth = Gui.Font.Width;
        int columns = Math.Max(0, (Width - (Padding * 2) - CaretGap - CaretWidth) / characterWidth);
        int first = Math.Max(0, _text.Length - columns);
        int textY = (Height - Gui.Font.Height) / 2;
        int argb = Palette.Text.ToArgb();
        for (int i = first; i < _text.Length; i++)
        {
            DrawChar(_text[i], Gui.Font, argb, Padding + ((i - first) * characterWidth), textY);
        }

        int caretX = Padding + ((_text.Length - first) * characterWidth) + CaretGap;
        DrawFrame(_caret, caretX, textY, CaretWidth, Gui.Font.Height);
    }

    /// <summary>Whether a key's character is one a text holds, as the UI kit's text box takes it.</summary>
    private static bool IsTyped(char c)
    {
        return char.IsLetterOrDigit(c) || char.IsPunctuation(c) || char.IsSymbol(c) || c == ' ';
    }
}
