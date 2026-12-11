// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using PegasiOS.Wasm4;

namespace PegasiOS.Apps;

/// <summary>
/// An element of an app's layout as the app's code sees it: found by its id, changed through
/// its properties. Each kind of element has the properties that make sense for it. Reading or
/// setting another one throws an <see cref="AppException"/>.
/// </summary>
internal abstract class AppElement
{
    /// <summary>The id the layout file gives the element.</summary>
    public string Id { get; }

    /// <summary>The element's name in a layout file ("Label"), for a message.</summary>
    public string Kind { get; }

    /// <summary>
    /// The row selected in a list, from 0, or -1 for none. Setting it scrolls nothing and
    /// raises no event; an index past the last row selects none.
    /// </summary>
    public virtual int SelectedIndex
    {
        get => throw Missing("selectedIndex");
        set => throw Missing("selectedIndex");
    }

    /// <summary>The buttons of a GamePad that are held now, by a finger or by a key.</summary>
    public virtual PadButtons HeldButtons => throw Missing("buttons");

    protected AppElement(string id, string kind)
    {
        Id = id;
        Kind = kind;
    }

    /// <summary>Sets what a label or a button says, or the right side of a row.</summary>
    public virtual void SetText(string text)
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
