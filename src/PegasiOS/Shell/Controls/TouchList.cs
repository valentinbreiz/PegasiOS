// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Skin;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// A list a finger scrolls and picks a row in, drawn like the rows of a card. A row is a title
/// with a detail on its right in a dimmer color, and may have a picture on its left and a note
/// under its title.
/// <para>
/// A finger that moves along the list drags its rows, and the list goes on a little after the
/// finger lifts. A tap selects the row it lands on, which stays lit. A finger that stays on a
/// row is a hold. While the list is marking, each row has a box and a tap turns its mark.
/// </para>
/// </summary>
internal sealed class TouchList : Component
{
    /// <summary>The height of a row that is one line: what a list's height is counted in.</summary>
    public const int RowHeight = ListRow.RowHeight;

    /// <summary>The height of a row when the rows have a note under their title.</summary>
    private const int TallRowHeight = 104;

    private const int Padding = 20;
    private const int IconSize = 56;
    private const int MarkSize = 36;

    /// <summary>Space between a row's box, its picture and its text.</summary>
    private const int Gap = 20;

    /// <summary>Space between a title and the note under it.</summary>
    private const int NoteGap = 4;

    private const int ThumbWidth = 6;
    private const int ThumbInset = 6;
    private const int MinThumbHeight = 40;

    private const char DetailSeparator = '\t';
    private const string Ellipsis = "...";

    /// <summary>How far a finger moves along the list before it drags the rows: under it, it still taps.</summary>
    private const int DragDistance = 14;

    /// <summary>How long a finger stays on a row before it is a hold.</summary>
    private const long HoldMilliseconds = 500;

    /// <summary>
    /// How long the finger's speed is read over. A pointer reports where it is less often than
    /// the shell asks: between two reports the finger looks still, and over less than this a
    /// speed is all or nothing.
    /// </summary>
    private const long SpeedWindowMilliseconds = 50;

    /// <summary>The fastest the list goes on once the finger lifted, in pixels a second.</summary>
    private const int MaxSpeed = 5000;

    /// <summary>The speed under which the list stops, in pixels a second.</summary>
    private const int StopSpeed = 40;

    /// <summary>How many times its speed the list would lose in a second: it wears off as it goes.</summary>
    private const int Friction = 2;

    /// <summary>The longest step the list makes in one pass, however long the pass took.</summary>
    private const long MaxStepMilliseconds = 100;

    private readonly Frame _selection;
    private readonly Frame _separator;
    private readonly Frame _markOff;
    private readonly Frame _markOn;
    private readonly Frame _thumb;
    private readonly Frame _corners;

    private readonly List<string> _titles = [];
    private readonly List<string> _details = [];
    private readonly List<string> _notes = [];
    private readonly List<Frame?> _icons = [];
    private readonly List<bool> _marks = [];

    private string _placeholder = string.Empty;
    private int _rowHeight = RowHeight;
    private bool _hasIcons;
    private int _selectedIndex = -1;
    private bool _marking;

    /// <summary>How far the rows are scrolled: the pixel of them at the top of the list.</summary>
    private int _offset;

    /// <summary>The row the finger went down on and still holds, -1 for none.</summary>
    private int _heldRow = -1;

    /// <summary>True from the press on the list until the finger lifts.</summary>
    private bool _tracking;

    /// <summary>The finger moved far enough to drag the rows: it taps nothing when it lifts.</summary>
    private bool _dragging;

    private int _pressY;
    private int _pressOffset;
    private long _pressTime;

    /// <summary>Where the finger was, and when, the last time its speed was read.</summary>
    private int _lastY;
    private long _lastTime;

    /// <summary>The speed the rows move at on their own, in pixels a second: positive towards the end.</summary>
    private int _speed;

    /// <summary>The list said it was near its end, for the rows it has now.</summary>
    private bool _endTold;

    /// <summary>Called after a tap selected another row. Not called when code sets the selection.</summary>
    public Action? Changed { get; set; }

    /// <summary>Called after every tap on a row, once the row is the one selected.</summary>
    public Action? Tapped { get; set; }

    /// <summary>
    /// Called when a finger stayed on a row, once the row is the one selected. The finger taps
    /// nothing when it lifts.
    /// </summary>
    public Action? Held { get; set; }

    /// <summary>Called after a tap turned a row's mark, while the list is marking.</summary>
    public Action? Marked { get; set; }

    /// <summary>
    /// Called when the list is within its own height of its last row, once for the rows it
    /// has: the time to add the rows that follow, for a list that is filled as it is read.
    /// </summary>
    public Action? Ended { get; set; }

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

    /// <summary>
    /// Whether each row has a box a tap marks. A list that starts or stops marking has no
    /// mark.
    /// </summary>
    public bool IsMarking
    {
        get => _marking;
        set
        {
            if (value == _marking)
            {
                return;
            }

            _marking = value;
            for (int i = 0; i < _marks.Count; i++)
            {
                _marks[i] = false;
            }

            MarkDirty();
        }
    }

    /// <summary>
    /// What the list says in its middle while it has no row, cut into lines as wide as the
    /// list. A line break starts a line.
    /// </summary>
    public string Placeholder
    {
        get => _placeholder;
        set
        {
            if (value != _placeholder)
            {
                _placeholder = value;
                MarkDirty();
            }
        }
    }

    /// <summary>How far the rows can be scrolled: what of them the list has no room for.</summary>
    private int MaxOffset => Math.Max(0, (_titles.Count * _rowHeight) - Height);

    /// <param name="rows">How many rows of one line the list shows: its height, until a layout gives it another.</param>
    public TouchList(int x, int y, int width, int rows) : base(x, y, width, rows * RowHeight)
    {
        SetNormalFrame(ShellSkin.GetFrame("list"));
        _selection = ShellSkin.GetFrame("list.selection");
        _separator = ShellSkin.GetFrame("list.separator");
        _markOff = ShellSkin.GetFrame("check.mark.off");
        _markOn = ShellSkin.GetFrame("check.mark.on");
        _thumb = ShellSkin.GetFrame("rail.vertical.thumb");
        _corners = ShellSkin.GetFrame("list.mask");
    }

    /// <summary>
    /// Replaces the rows by rows of one line, and clears the selection and the marks. In a
    /// row's text, a tab separates the title from the detail. A finger that is down on a row
    /// keeps holding the row at that place: a list filled again on a timer must not lose the
    /// tap it interrupts.
    /// </summary>
    public void SetItems(IReadOnlyList<string> items)
    {
        ClearRows();
        for (int i = 0; i < items.Count; i++)
        {
            string item = items[i];
            int tab = item.IndexOf(DetailSeparator);
            AddRow(tab < 0 ? item : item.Substring(0, tab), tab < 0 ? string.Empty : item.Substring(tab + 1), string.Empty, null);
        }

        RowsChanged(RowHeight, false);
    }

    /// <summary>
    /// Replaces the rows, and clears the selection and the marks. The rows are taller when one
    /// of them has a note, and all leave room for a picture when one of them has one.
    /// </summary>
    public void SetRows(IReadOnlyList<ListItem> rows)
    {
        ClearRows();
        bool notes = false;
        bool icons = false;
        for (int i = 0; i < rows.Count; i++)
        {
            ListItem row = rows[i];
            Frame? icon = ListIcons.Find(row.Icon);
            AddRow(row.Title, row.Detail, row.Note, icon);
            notes |= row.Note.Length > 0;
            icons |= icon is not null;
        }

        RowsChanged(notes ? TallRowHeight : RowHeight, icons);
    }

    /// <summary>
    /// Adds rows after the ones the list has. The selection, the marks and the place the list
    /// is scrolled to stay, and the new rows have no mark.
    /// </summary>
    public void AddRows(IReadOnlyList<ListItem> rows)
    {
        bool notes = _rowHeight == TallRowHeight;
        for (int i = 0; i < rows.Count; i++)
        {
            ListItem row = rows[i];
            Frame? icon = ListIcons.Find(row.Icon);
            AddRow(row.Title, row.Detail, row.Note, icon);
            notes |= row.Note.Length > 0;
            _hasIcons |= icon is not null;
        }

        _rowHeight = notes ? TallRowHeight : RowHeight;
        _endTold = false;
        MarkDirty();
    }

    /// <summary>Marks a row or clears its mark, while the list is marking. A row the list does not have is left out.</summary>
    public void SetMark(int index, bool marked)
    {
        if (_marking && index >= 0 && index < _marks.Count && _marks[index] != marked)
        {
            _marks[index] = marked;
            MarkDirty();
        }
    }

    /// <summary>Marks every row or clears every mark, while the list is marking.</summary>
    public void SetAllMarks(bool marked)
    {
        if (!_marking)
        {
            return;
        }

        for (int i = 0; i < _marks.Count; i++)
        {
            _marks[i] = marked;
        }

        MarkDirty();
    }

    /// <summary>The rows that are marked, from 0, in order.</summary>
    public List<int> GetMarks()
    {
        List<int> marked = [];
        for (int i = 0; i < _marks.Count; i++)
        {
            if (_marks[i])
            {
                marked.Add(i);
            }
        }

        return marked;
    }

    /// <summary>Scrolls no further than it takes to show a row whole. A row the list does not have is left out.</summary>
    public void ShowRow(int index)
    {
        if (index < 0 || index >= _titles.Count)
        {
            return;
        }

        _speed = 0;
        int top = index * _rowHeight;
        if (top < _offset)
        {
            ScrollTo(top);
        }
        else if (top + _rowHeight > _offset + Height)
        {
            ScrollTo(top + _rowHeight - Height);
        }
    }

    /// <summary>A layout gave the list another height: the rows stay within it.</summary>
    public override void SetSize(int width, int height)
    {
        base.SetSize(width, height);
        ScrollTo(_offset);
    }

    /// <summary>
    /// Follows the finger: a press and a release on the same row are a tap, as on a button,
    /// and a finger that moves along the list drags the rows.
    /// </summary>
    public override void Update()
    {
        PointerManager pointer = Gui.Pointer;
        long now = Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

        if (pointer.IsLeftPressOn(this))
        {
            Press(pointer, now);
        }
        else if (_tracking && pointer.IsLeftButtonDown)
        {
            Track(pointer, now);
        }
        else if (_tracking)
        {
            Release(pointer, now);
        }
        else
        {
            Glide(now);
        }

        if (!_endTold && Ended is not null && _titles.Count > 0 && _offset + Height >= MaxOffset)
        {
            _endTold = true;
            Ended();
        }
    }

    public override void Draw()
    {
        Clear(Color.Transparent);
        DrawFrame(Frame, 0, 0, Width, Height);

        int count = _titles.Count;
        if (count == 0)
        {
            DrawPlaceholder();
            return;
        }

        int first = _offset / _rowHeight;
        int top = (first * _rowHeight) - _offset;
        for (int i = first; i < count && top < Height; i++)
        {
            DrawRow(i, top, i < count - 1);
            top += _rowHeight;
        }

        int scrollable = MaxOffset;
        if (scrollable > 0)
        {
            // A row cut by the list's edge is drawn square to it: the skin puts the screen's
            // color back around the card's round corners.
            DrawFrame(_corners, 0, 0, Width, Height);
            DrawThumb(scrollable);
        }
    }

    private void Press(PointerManager pointer, long now)
    {
        // A finger on a list that still moves stops it, and picks nothing.
        bool moving = _speed != 0;
        _speed = 0;
        _tracking = true;
        _dragging = false;
        _pressY = pointer.Y;
        _pressOffset = _offset;
        _pressTime = now;
        _lastY = pointer.Y;
        _lastTime = now;
        Hold(moving ? -1 : RowAt(pointer.X, pointer.Y));
    }

    private void Track(PointerManager pointer, long now)
    {
        int moved = pointer.Y - _pressY;
        if (!_dragging && Math.Abs(moved) > DragDistance && MaxOffset > 0)
        {
            _dragging = true;
            _lastY = pointer.Y;
            _lastTime = now;
            Hold(-1);
        }

        if (_dragging)
        {
            ScrollTo(_pressOffset - moved);

            // The speed the finger had over the last moments is the one it throws the rows
            // with: a finger that stops before it lifts throws nothing.
            long elapsed = now - _lastTime;
            if (elapsed >= SpeedWindowMilliseconds)
            {
                _speed = (int)Math.Clamp((_lastY - pointer.Y) * 1000L / elapsed, -MaxSpeed, MaxSpeed);
                _lastY = pointer.Y;
                _lastTime = now;
            }

            return;
        }

        if (_heldRow >= 0 && Held is not null && !_marking && now - _pressTime >= HoldMilliseconds)
        {
            // The release that follows is no tap.
            int row = _heldRow;
            Hold(-1);
            SelectedIndex = row;
            Held();
        }
    }

    private void Release(PointerManager pointer, long now)
    {
        _tracking = false;
        _lastTime = now;
        if (_dragging)
        {
            _dragging = false;
            return;
        }

        int held = _heldRow;
        Hold(-1);

        // A tap is the release seen on the row. A list hidden while a row was held comes back
        // with the button already up: that one is not a tap.
        if (held >= 0 && pointer.IsLeftButtonReleased && RowAt(pointer.X, pointer.Y) == held)
        {
            Tap(held);
        }
    }

    private void Tap(int row)
    {
        if (_marking)
        {
            _marks[row] = !_marks[row];
            MarkDirty();
            Marked?.Invoke();
            return;
        }

        bool changed = row != _selectedIndex;
        SelectedIndex = row;
        if (changed)
        {
            Changed?.Invoke();
        }

        Tapped?.Invoke();
    }

    /// <summary>Moves the rows at the speed the finger left them, which wears off.</summary>
    private void Glide(long now)
    {
        if (_speed == 0)
        {
            return;
        }

        // A pass too short to move the rows a pixel leaves its time to the next one.
        long elapsed = Math.Min(now - _lastTime, MaxStepMilliseconds);
        int step = (int)(_speed * elapsed / 1000);
        if (step == 0)
        {
            return;
        }

        _lastTime = now;
        ScrollTo(_offset + step);
        _speed -= (int)(_speed * Friction * elapsed / 1000);
        if (Math.Abs(_speed) < StopSpeed || _offset == 0 || _offset == MaxOffset)
        {
            _speed = 0;
        }
    }

    private void DrawRow(int index, int top, bool separated)
    {
        bool marked = _marking && _marks[index];
        if (index == _selectedIndex || index == _heldRow || marked)
        {
            DrawFrame(_selection, 0, top, Width, _rowHeight);
        }

        int left = Padding;
        if (_marking)
        {
            DrawFrame(marked ? _markOn : _markOff, left, top + ((_rowHeight - MarkSize) / 2), MarkSize, MarkSize);
            left += MarkSize + Gap;
        }

        if (_hasIcons)
        {
            DrawFrame(_icons[index], left, top + ((_rowHeight - IconSize) / 2), IconSize, IconSize);
            left += IconSize + Gap;
        }

        int fontHeight = Gui.Font.Height;
        string detail = _details[index];
        int right = Width - Padding;
        if (detail.Length > 0)
        {
            right -= Gui.Font.MeasureString(detail);
            DrawString(detail, Gui.Font, Palette.DimText, right, top + ((_rowHeight - fontHeight) / 2));
        }

        string note = _notes[index];
        if (note.Length > 0)
        {
            int titleY = top + ((_rowHeight - (fontHeight * 2) - NoteGap) / 2);
            DrawFitted(_titles[index], Palette.Text, left, titleY, right - left);
            DrawFitted(note, Palette.DimText, left, titleY + fontHeight + NoteGap, right - left);
        }
        else
        {
            DrawFitted(_titles[index], Palette.Text, left, top + ((_rowHeight - fontHeight) / 2), right - left);
        }

        if (separated)
        {
            // The skin places the line at the bottom of the rectangle and stretches it across.
            DrawFrame(_separator, Padding, top, Width - (Padding * 2), _rowHeight);
        }
    }

    /// <summary>
    /// Draws a text in a width: whole when it fits, and when it does not, cut a character
    /// short of the width, with three dots.
    /// </summary>
    private void DrawFitted(string text, Color color, int x, int y, int width)
    {
        int characterWidth = Gui.Font.Width;
        if (text.Length * characterWidth <= width)
        {
            DrawString(text, Gui.Font, color, x, y);
            return;
        }

        int kept = Math.Max(0, (width / characterWidth) - 1 - Ellipsis.Length);
        int argb = color.ToArgb();
        for (int i = 0; i < kept; i++)
        {
            DrawChar(text[i], Gui.Font, argb, x + (i * characterWidth), y);
        }

        DrawString(Ellipsis, Gui.Font, color, x + (kept * characterWidth), y);
    }

    private void DrawPlaceholder()
    {
        int fontHeight = Gui.Font.Height;
        List<string> lines = TextLines.Wrap(_placeholder, (Width - (Padding * 2)) / Gui.Font.Width, Math.Max(1, Height / fontHeight));
        int top = (Height - (lines.Count * fontHeight)) / 2;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            DrawString(line, Gui.Font, Palette.DimText, (Width - Gui.Font.MeasureString(line)) / 2, top + (i * fontHeight));
        }
    }

    /// <summary>The thumb on the right of a list that has more rows than room: where the list is among them.</summary>
    /// <param name="scrollable">How far the rows can be scrolled, more than 0.</param>
    private void DrawThumb(int scrollable)
    {
        int rail = Height - (ThumbInset * 2);
        int height = Math.Max(MinThumbHeight, (int)((long)rail * Height / (Height + scrollable)));
        int top = ThumbInset + (int)((long)(rail - height) * _offset / scrollable);
        DrawFrame(_thumb, Width - ThumbInset - ThumbWidth, top, ThumbWidth, height);
    }

    private void ClearRows()
    {
        _titles.Clear();
        _details.Clear();
        _notes.Clear();
        _icons.Clear();
        _marks.Clear();
    }

    private void AddRow(string title, string detail, string note, Frame? icon)
    {
        _titles.Add(title);
        _details.Add(detail);
        _notes.Add(note);
        _icons.Add(icon);
        _marks.Add(false);
    }

    /// <summary>The rows were replaced: nothing is selected, and the list stays within them.</summary>
    private void RowsChanged(int rowHeight, bool hasIcons)
    {
        _rowHeight = rowHeight;
        _hasIcons = hasIcons;
        _endTold = false;
        _selectedIndex = -1;
        if (_heldRow >= _titles.Count)
        {
            _heldRow = -1;
        }

        _offset = Math.Min(_offset, MaxOffset);
        MarkDirty();
    }

    private void Hold(int row)
    {
        if (row != _heldRow)
        {
            _heldRow = row;
            MarkDirty();
        }
    }

    private void ScrollTo(int offset)
    {
        int clamped = Math.Clamp(offset, 0, MaxOffset);
        if (clamped != _offset)
        {
            _offset = clamped;
            MarkDirty();
        }
    }

    /// <summary>The row under a point of the panel, -1 when the point is off the list or under its last row.</summary>
    private int RowAt(int panelX, int panelY)
    {
        if (!IsInside(panelX, panelY))
        {
            return -1;
        }

        int row = (panelY - AbsoluteY + _offset) / _rowHeight;
        return row >= 0 && row < _titles.Count ? row : -1;
    }
}
