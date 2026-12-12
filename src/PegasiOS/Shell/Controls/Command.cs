// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using Aura.UI.Skin;

namespace PegasiOS.Shell.Controls;

/// <summary>A command of a <see cref="CommandBar"/>: a glyph, a word under it, and what a tap runs.</summary>
internal sealed class Command
{
    private readonly CommandBar _bar;
    private string _text;
    private bool _enabled = true;

    /// <summary>The frame of the skin the command shows.</summary>
    public Frame Glyph { get; }

    /// <summary>Called on a tap on the command.</summary>
    public Action? Click { get; set; }

    /// <summary>The word under the glyph.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (value != _text)
            {
                _text = value;
                _bar.MarkDirty();
            }
        }
    }

    /// <summary>A command that is not enabled is dimmed and ignores the finger.</summary>
    public bool IsEnabled
    {
        get => _enabled;
        set
        {
            if (value != _enabled)
            {
                _enabled = value;
                _bar.MarkDirty();
            }
        }
    }

    public Command(CommandBar bar, Frame glyph, string text)
    {
        _bar = bar;
        Glyph = glyph;
        _text = text;
    }
}
