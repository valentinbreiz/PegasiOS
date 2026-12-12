// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using Cosmos.Kernel.System.Graphics;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// What a screen shows while one of its dialogs is open, over all the rest: the screen as it
/// was, dimmed, the dialog in the middle, and the keyboard under it when the dialog has a
/// field. Nothing under the layer takes the finger. The screen is drawn once, when the dialog
/// opens: what changes under the layer shows when it closes.
/// </summary>
internal sealed class DialogLayer : Container
{
    /// <summary>The least space between a dialog and the top of the screen.</summary>
    private const int Margin = 24;

    private const int OpaqueAlpha = unchecked((int)0xFF000000);

    /// <summary>Keeps the upper seven bits of each color of a pixel moved one bit down: half its light.</summary>
    private const int HalfLightMask = 0x007F7F7F;

    private readonly List<Dialog> _dialogs;
    private readonly Keyboard _keyboard;

    /// <summary>The screen under the layer, dimmed, as it was when the dialog opened.</summary>
    private int[] _backdrop = [];

    /// <summary>The dialog shown, null while the layer is not.</summary>
    public Dialog? Open { get; private set; }

    /// <param name="dialogs">The dialogs the layer can show, which become its children.</param>
    public DialogLayer(int width, int height, List<Dialog> dialogs) : base(0, 0, width, height)
    {
        _dialogs = dialogs;
        _keyboard = new Keyboard(0, height - Keyboard.BoardHeight, width);
        AddChild(_keyboard);
        for (int i = 0; i < dialogs.Count; i++)
        {
            AddChild(dialogs[i]);
        }

        Arrange();
    }

    /// <summary>Shows a dialog over the screen.</summary>
    /// <param name="screen">The screen as it is drawn now, without the layer.</param>
    public void Show(Dialog dialog, Canvas screen)
    {
        int[] pixels = screen.GetBuffer() ?? [];
        if (_backdrop.Length != pixels.Length)
        {
            _backdrop = new int[pixels.Length];
        }

        for (int i = 0; i < pixels.Length; i++)
        {
            _backdrop[i] = OpaqueAlpha | ((pixels[i] >> 1) & HalfLightMask);
        }

        Open = dialog;

        // A name starts with a capital.
        _keyboard.IsShifted = dialog.Field is { Text.Length: 0 };
        Arrange();
    }

    /// <summary>Takes the layer off the screen.</summary>
    public void Hide()
    {
        Open = null;
        Arrange();
    }

    /// <summary>
    /// Shows the dialog that is open and nothing else of the layer. A component that is shown
    /// or hidden shows or hides all it holds: the screen calls this again when it comes back.
    /// </summary>
    public void Arrange()
    {
        Dialog? open = Open;
        Visible = open is not null;
        for (int i = 0; i < _dialogs.Count; i++)
        {
            _dialogs[i].Visible = ReferenceEquals(_dialogs[i], open);
        }

        _keyboard.Visible = open?.Field is not null;
        Place();
        MarkDirty();
    }

    /// <summary>The keyboard first: what it types reaches the dialog's field in the same pass.</summary>
    public override void Update()
    {
        Dialog? open = Open;
        if (open is null)
        {
            return;
        }

        if (_keyboard.Visible)
        {
            _keyboard.Update();
        }

        open.Update();

        // The dialog takes the height of its text, which the screen's code may change.
        Place();
    }

    protected override void DrawBackground()
    {
        GetBuffer().DrawArray(_backdrop, 0, 0, Width, Height);
    }

    /// <summary>Puts the dialog in the middle of the room the layer has over the keyboard.</summary>
    private void Place()
    {
        Dialog? open = Open;
        if (open is null)
        {
            return;
        }

        int room = _keyboard.Visible ? Height - Keyboard.BoardHeight : Height;
        int x = (Width - open.Width) / 2;
        int y = Math.Max(Margin, (room - open.Height) / 2);
        if (open.X != x || open.Y != y)
        {
            open.X = x;
            open.Y = y;
            MarkDirty();
        }
    }
}
