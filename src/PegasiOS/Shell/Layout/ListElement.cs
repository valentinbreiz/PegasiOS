// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// A ListBox of a layout: its rows, the one selected, the ones marked, and what it says while
/// it has none.
/// </summary>
internal sealed class ListElement : AppElement
{
    /// <summary>What an app gives as the index of a row to mean every row.</summary>
    private const int EveryRow = -1;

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

    public override void SetText(string text)
    {
        _list.Placeholder = text;
    }

    public override string GetText()
    {
        return _list.Placeholder;
    }

    public override void SetItems(IReadOnlyList<string> items)
    {
        _list.SetItems(items);
    }

    public override void SetRows(IReadOnlyList<ListItem> rows)
    {
        _list.SetRows(rows);
    }

    public override void AddRows(IReadOnlyList<ListItem> rows)
    {
        _list.AddRows(rows);
    }

    public override void ShowRow(int index)
    {
        _list.ShowRow(index);
    }

    public override void SetMarking(bool marking)
    {
        _list.IsMarking = marking;
    }

    public override void SetMark(int index, bool marked)
    {
        if (index == EveryRow)
        {
            _list.SetAllMarks(marked);
        }
        else
        {
            _list.SetMark(index, marked);
        }
    }

    public override IReadOnlyList<int> GetMarks()
    {
        return _list.GetMarks();
    }
}
