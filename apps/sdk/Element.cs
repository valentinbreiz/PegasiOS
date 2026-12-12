// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;

namespace PegasiOS.Sdk;

/// <summary>
/// An element of the app's layout, which <see cref="App.Find" /> gives. Asking an element for
/// what it does not have (the rows of a Label) stops the app.
/// </summary>
public readonly struct Element
{
    /// <summary>What the system takes as the index of a row to mean every row.</summary>
    private const int EveryRow = -1;

    private readonly uint _number;

    /// <summary>The row selected in a ListBox, from 0, or -1 for none. Setting it raises no event.</summary>
    public int SelectedIndex
    {
        get => AppImports.SelectedIndex(_number);
        set => AppImports.Select(_number, value);
    }

    /// <summary>Whether a Switch is on. Setting it raises no event.</summary>
    public bool Checked
    {
        get => AppImports.Checked(_number);
        set => AppImports.SetChecked(_number, value);
    }

    /// <summary>
    /// Where the knob of a Slider is, from 0 to 100. A value outside is brought back to the
    /// nearest. Setting it raises no event.
    /// </summary>
    public int Value
    {
        get => AppImports.Value(_number);
        set => AppImports.SetValue(_number, value);
    }

    /// <summary>The buttons of a GamePad that are held now, by a finger or by a key.</summary>
    public PadButtons Buttons => AppImports.Buttons(_number);

    /// <summary>
    /// Whether a ListBox is marking: each row then has a box, and a tap marks the row or
    /// clears its mark where it would select the row. A list that starts or stops marking has
    /// no mark.
    /// </summary>
    public bool Marking
    {
        set => AppImports.SetMarking(_number, value);
    }

    /// <summary>Whether a Command can be tapped. One that cannot is dimmed.</summary>
    public bool Enabled
    {
        set => AppImports.SetEnabled(_number, value);
    }

    internal Element(uint number)
    {
        _number = number;
    }

    /// <summary>
    /// Sets what a Label, a Button, an AuraButton or a Command says, the value on the right of
    /// a Row, the text a TextBox or a TextField holds, what a Dialog says under its title, or
    /// what a ListBox says while it has no row.
    /// </summary>
    public void SetText(string text)
    {
        AppImports.SetText(_number, text);
    }

    /// <summary>What <see cref="SetText" /> sets, as it is now: in a TextBox or a TextField, what was typed.</summary>
    public string GetText()
    {
        return AppImports.Text(_number);
    }

    /// <summary>
    /// Sets the rows of a ListBox, each one line. In a row, a tab separates the title, on the
    /// left, from the detail, on the right. It clears the selection and the marks.
    /// </summary>
    public void SetItems(List<string> items)
    {
        AppImports.SetItems(_number, items.ToArray());
    }

    /// <summary>
    /// Sets the rows of a ListBox, 1024 at most, each with what a <see cref="ListRow" /> has:
    /// a picture, a title, a note under it, a detail on the right. It clears the selection and
    /// the marks. The list stays where it was scrolled to, as far as the new rows go.
    /// </summary>
    public void SetRows(List<ListRow> rows)
    {
        AppImports.SetRows(_number, rows.ToArray());
    }

    /// <summary>
    /// Adds rows after the ones a ListBox has. Its selection, its marks and the place it is
    /// scrolled to stay. With the list's onEnd event, which says the list is near its last
    /// row, it fills a long list as it is read, a part in each call.
    /// </summary>
    public void AddRows(List<ListRow> rows)
    {
        AppImports.AddRows(_number, rows.ToArray());
    }

    /// <summary>Scrolls a ListBox no further than it takes to show a row whole.</summary>
    public void ShowRow(int index)
    {
        AppImports.ShowRow(_number, index);
    }

    /// <summary>Marks a row of a ListBox that is marking, or clears its mark. It raises no event.</summary>
    public void SetMark(int index, bool marked)
    {
        AppImports.SetMark(_number, index, marked);
    }

    /// <summary>Marks every row of a ListBox that is marking, or clears every mark. It raises no event.</summary>
    public void SetAllMarks(bool marked)
    {
        AppImports.SetMark(_number, EveryRow, marked);
    }

    /// <summary>The rows of a ListBox that are marked, from 0, in order.</summary>
    public int[] GetMarks()
    {
        return AppImports.Marks(_number);
    }

    /// <summary>
    /// Shows a CommandBar, or opens a Dialog over the screen, in place of the one that is
    /// open. It raises no event.
    /// </summary>
    public void Show()
    {
        AppImports.Show(_number);
    }

    /// <summary>
    /// Hides a CommandBar, whose place the other elements take, or closes a Dialog. It raises
    /// no event.
    /// </summary>
    public void Hide()
    {
        AppImports.Hide(_number);
    }

    /// <summary>
    /// Runs frames of the cartridge of a Wasm4, six at most, with those buttons held on its
    /// gamepad, and shows the screen the last one left. A cartridge is written for 60 frames
    /// a second. One that stops, or takes too long over a frame, stops the app. The package
    /// asks for it with &lt;Uses interface="wasm4" /&gt;.
    /// </summary>
    public void RunFrames(int frames, Wasm4Buttons buttons)
    {
        Wasm4Imports.Run(_number, (uint)frames, buttons);
    }
}
