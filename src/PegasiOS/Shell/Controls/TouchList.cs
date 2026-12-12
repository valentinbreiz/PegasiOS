// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.Drawing;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Skin;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// A list a finger picks a row in: each row a title on the left and, on the right, a detail in
/// a dimmer color, drawn like the rows of a card. A tap selects the row it lands on, which
/// stays lit. The list is as tall as the rows it was created for: it does not scroll yet, and
/// rows past its height are not shown.
/// </summary>
internal sealed class TouchList : Component
{
    private const int RowHeight = ListRow.RowHeight;
    private const int Padding = 20;
    private const char DetailSeparator = '\t';

    private readonly Frame _selection;
    private readonly Frame _separator;
    private readonly List<string> _titles = [];
    private readonly List<string> _details = [];
    private int _selectedIndex = -1;

    /// <summary>The row the finger went down on and still holds, -1 for none.</summary>
    private int _heldRow = -1;

    /// <summary>Called after a tap selected another row. Not called when code sets the selection.</summary>
    public Action? Changed { get; set; }

    /// <summary>The row selected, from 0, or -1 for none. An index the list has no row for selects none.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int index = value >= 0 && value < _titles.Count ? value : -1;
            if (index != _selectedIndex)
            {
                _selectedIndex = index;
                MarkDirty();
            }
        }
    }

    /// <summary>How many rows of the list show at once.</summary>
    private int VisibleRows => Math.Min(_titles.Count, Height / RowHeight);

    /// <param name="rows">How many rows the list shows: its height.</param>
    public TouchList(int x, int y, int width, int rows) : base(x, y, width, rows * RowHeight)
    {
        SetNormalFrame(ShellSkin.GetFrame("list"));
        _selection = ShellSkin.GetFrame("list.selection");
        _separator = ShellSkin.GetFrame("list.separator");
    }

    /// <summary>
    /// Replaces the rows, and clears the selection. In a row's text, a tab separates the title
    /// from the detail. A finger that is down on a row keeps holding the row at that place: a
    /// list filled again on a timer must not lose the tap it interrupts.
    /// </summary>
    public void SetItems(IReadOnlyList<string> items)
    {
        _titles.Clear();
        _details.Clear();
        for (int i = 0; i < items.Count; i++)
        {
            string item = items[i];
            int tab = item.IndexOf(DetailSeparator);
            _titles.Add(tab < 0 ? item : item.Substring(0, tab));
            _details.Add(tab < 0 ? string.Empty : item.Substring(tab + 1));
        }

        _selectedIndex = -1;
        if (_heldRow >= VisibleRows)
        {
            _heldRow = -1;
        }

        MarkDirty();
    }

    /// <summary>A tap is a press and a release on the same row, as on a button.</summary>
    public override void Update()
    {
        PointerManager pointer = Gui.Pointer;
        int row = RowAt(pointer.X, pointer.Y);

        if (pointer.IsLeftPressOn(this))
        {
            if (row != _heldRow)
            {
                _heldRow = row;
                MarkDirty();
            }
        }
        else if (_heldRow >= 0 && !pointer.IsLeftButtonDown)
        {
            int held = _heldRow;
            _heldRow = -1;
            MarkDirty();

            if (row == held && pointer.IsLeftButtonReleased && held != _selectedIndex)
            {
                _selectedIndex = held;
                Changed?.Invoke();
            }
        }
    }

    public override void Draw()
    {
        Clear(Color.Transparent);
        DrawFrame(Frame, 0, 0, Width, Height);

        int rows = VisibleRows;
        int textY = (RowHeight - Gui.Font.Height) / 2;
        for (int i = 0; i < rows; i++)
        {
            int top = i * RowHeight;
            if (i == _selectedIndex || i == _heldRow)
            {
                DrawFrame(_selection, 0, top, Width, RowHeight);
            }

            DrawString(_titles[i], Gui.Font, Palette.Text, Padding, top + textY);

            string detail = _details[i];
            DrawString(detail, Gui.Font, Palette.DimText, Width - Padding - Gui.Font.MeasureString(detail), top + textY);

            if (i < rows - 1)
            {
                // The skin places the line at the bottom of the rectangle and stretches it across.
                DrawFrame(_separator, Padding, top, Width - (Padding * 2), RowHeight);
            }
        }
    }

    /// <summary>The row under a point of the panel, -1 when the point is off the list or under its last row.</summary>
    private int RowAt(int panelX, int panelY)
    {
        if (!IsInside(panelX, panelY))
        {
            return -1;
        }

        int row = (panelY - AbsoluteY) / RowHeight;
        return row >= 0 && row < VisibleRows ? row : -1;
    }
}
