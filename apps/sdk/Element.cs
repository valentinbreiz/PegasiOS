// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;

namespace PegasiOS.Sdk;

/// <summary>
/// An element of the app's layout, which <see cref="App.Find" /> gives. Asking an element for
/// what it does not have (the rows of a Label) stops the app.
/// </summary>
public readonly struct Element
{
    private readonly uint _number;

    /// <summary>The row selected in a ListBox, from 0, or -1 for none. Setting it raises no event.</summary>
    public int SelectedIndex
    {
        get => AppImports.SelectedIndex(_number);
        set => AppImports.Select(_number, value);
    }

    internal Element(uint number)
    {
        _number = number;
    }

    /// <summary>Sets what a Label or a Button says, or the value on the right of a Row.</summary>
    public void SetText(string text)
    {
        AppImports.SetText(_number, text);
    }

    /// <summary>
    /// Sets the rows of a ListBox. In a row, a tab separates the title, on the left, from the
    /// detail, on the right. It clears the selection.
    /// </summary>
    public void SetItems(List<string> items)
    {
        AppImports.SetItems(_number, items.ToArray());
    }
}
