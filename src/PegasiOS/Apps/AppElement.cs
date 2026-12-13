// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using PegasiOS.Apps.Abi;
using PegasiOS.Wasm4;

namespace PegasiOS.Apps;

/// <summary>
/// An element of an app's layout as the app's code sees it: found by its id, changed through
/// its properties. Each kind of element has the properties that make sense for it. Reading or
/// setting another one throws an <see cref="AppException"/>.
/// </summary>
internal abstract class AppElement
{
    /// <summary>The progress of a button that shows none.</summary>
    public const int NoProgress = -1;

    /// <summary>The id the layout file gives the element.</summary>
    public string Id { get; }

    /// <summary>The element's name in a layout file ("Label"), for a message.</summary>
    public string Kind { get; }

    /// <summary>
    /// The row selected in a list, or the color chosen in a grid of colors, from 0, or -1 for
    /// none. Setting it scrolls nothing and raises no event; an index past the last selects none.
    /// </summary>
    public virtual int SelectedIndex
    {
        get => throw Missing("selectedIndex");
        set => throw Missing("selectedIndex");
    }

    /// <summary>The buttons of a GamePad that are held now, by a finger or by a key.</summary>
    public virtual PadButtons HeldButtons => throw Missing("buttons");

    /// <summary>Whether a switch is on. Setting it raises no event.</summary>
    public virtual bool IsChecked
    {
        get => throw Missing("checked state");
        set => throw Missing("checked state");
    }

    /// <summary>
    /// The longest text <see cref="SetText"/> takes, in bytes of UTF-8: what a screen has a use
    /// for, and more for an element that holds a file's text.
    /// </summary>
    public virtual int MaxTextBytes => AppReader.MaxLength;

    /// <summary>
    /// The text of a text area as a file holds it, which the storage reads and writes without
    /// the text passing through the app: the area keeps the ends of the file's lines for when
    /// the text is written again (<see cref="LineEnds"/>). Setting it raises no event.
    /// </summary>
    public virtual string FileText
    {
        get => throw Missing("text of a file");
        set => throw Missing("text of a file");
    }

    protected AppElement(string id, string kind)
    {
        Id = id;
        Kind = kind;
    }

    /// <summary>
    /// Sets what a label, a button or a command says, the right side of a row, what a field or
    /// a text area holds, what a dialog says under its title, or what a list says while it has
    /// no row.
    /// </summary>
    public virtual void SetText(string text)
    {
        throw Missing("text");
    }

    /// <summary>What <see cref="SetText"/> sets, as it is now: in a field, what was typed.</summary>
    public virtual string GetText()
    {
        throw Missing("text");
    }

    /// <summary>
    /// Replaces the rows of a list, which clears its selection. In a row, a tab separates the
    /// title, on the left, from the detail, on the right.
    /// </summary>
    public virtual void SetItems(IReadOnlyList<string> items)
    {
        throw Missing("items");
    }

    /// <summary>
    /// Replaces the rows of a list by rows that may have a picture and a note, which clears
    /// its selection and its marks.
    /// </summary>
    public virtual void SetRows(IReadOnlyList<ListRow> rows)
    {
        throw Missing("rows");
    }

    /// <summary>
    /// Adds rows after the ones a list has. Its selection, its marks and the place it is
    /// scrolled to stay.
    /// </summary>
    public virtual void AddRows(IReadOnlyList<ListRow> rows)
    {
        throw Missing("rows");
    }

    /// <summary>
    /// Replaces the colors of a grid of colors, each 0xRRGGBB, which chooses none. A grid has
    /// room for so many.
    /// </summary>
    public virtual void SetColors(IReadOnlyList<int> colors)
    {
        throw Missing("colors");
    }

    /// <summary>Scrolls a list no further than it takes to show a row whole.</summary>
    public virtual void ShowRow(int index)
    {
        throw Missing("rows");
    }

    /// <summary>
    /// Starts or stops the marking of a list: while it is marking, each row has a box a tap
    /// marks. A list that starts or stops marking has no mark.
    /// </summary>
    public virtual void SetMarking(bool marking)
    {
        throw Missing("marks");
    }

    /// <summary>Marks a row of a list that is marking, or clears its mark. An index of -1 is every row.</summary>
    public virtual void SetMark(int index, bool marked)
    {
        throw Missing("marks");
    }

    /// <summary>The rows of a list that are marked, from 0, in order.</summary>
    public virtual IReadOnlyList<int> GetMarks()
    {
        throw Missing("marks");
    }

    /// <summary>Shows or hides a command bar, or opens or closes a dialog. It raises no event.</summary>
    public virtual void SetShown(bool shown)
    {
        throw Missing("way to be shown or hidden");
    }

    /// <summary>Whether a command can be tapped. One that cannot is dimmed.</summary>
    public virtual void SetEnabled(bool enabled)
    {
        throw Missing("enabled state");
    }

    /// <summary>
    /// Shows on a button how far what it started is, in hundredths: the button fills from its
    /// left, and takes no tap meanwhile. <see cref="NoProgress"/> gives the button back.
    /// </summary>
    public virtual void SetProgress(int hundredths)
    {
        throw Missing("progress");
    }

    /// <summary>
    /// Runs frames of the cartridge of a Wasm4, with those buttons held on its first gamepad,
    /// and shows the screen the last one left.
    /// </summary>
    /// <exception cref="AppException">The cartridge stopped: it trapped, or a frame ran too long.</exception>
    public virtual void RunFrames(int frames, Wasm4Buttons buttons)
    {
        throw Missing("cartridge");
    }

    private AppException Missing(string property)
    {
        return new AppException($"{Kind} '{Id}' has no {property}.");
    }
}
