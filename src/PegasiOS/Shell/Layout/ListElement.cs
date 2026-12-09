// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A ListBox of a layout: its rows and the one selected.</summary>
internal sealed class ListElement : AppElement
{
    private readonly TouchList _list;

    public override int SelectedIndex
    {
        get => _list.SelectedIndex;
        set => _list.SelectedIndex = value;
    }

    public ListElement(string id, TouchList list) : base(id, "ListBox")
    {
        _list = list;
    }

    public override void SetItems(IReadOnlyList<string> items)
    {
        _list.SetItems(items);
    }
}
