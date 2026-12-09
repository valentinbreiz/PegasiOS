// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Runtime.InteropServices;

namespace PegasiOS.Sdk;

/// <summary>
/// An element of the app's layout, which <see cref="App.Find" /> gives. Asking an element for
/// what it does not have (the rows of a Label) stops the app.
/// </summary>
public readonly unsafe struct Element
{
    private readonly int _number;

    /// <summary>The row selected in a ListBox, from 0, or -1 for none. Setting it raises no event.</summary>
    public int SelectedIndex
    {
        get => GetSelectedIndex(_number);
        set => Select(_number, value);
    }

    internal Element(int number)
    {
        _number = number;
    }

    /// <summary>Sets what a Label or a Button says, or the value on the right of a Row.</summary>
    public void SetText(ReadOnlySpan<byte> text)
    {
        fixed (byte* pointer = text)
        {
            SetText(_number, pointer, text.Length);
        }
    }

    /// <summary>
    /// Sets the rows of a ListBox, one on each line of the text ('\n' between two rows). In a
    /// row, a tab separates the title, on the left, from the detail, on the right. It clears
    /// the selection.
    /// </summary>
    public void SetItems(ReadOnlySpan<byte> items)
    {
        fixed (byte* pointer = items)
        {
            SetItems(_number, pointer, items.Length);
        }
    }

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "set_text")]
    private static extern void SetText(int element, byte* text, int length);

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "set_items")]
    private static extern void SetItems(int element, byte* items, int length);

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "selected_index")]
    private static extern int GetSelectedIndex(int element);

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "select")]
    private static extern void Select(int element, int index);
}
