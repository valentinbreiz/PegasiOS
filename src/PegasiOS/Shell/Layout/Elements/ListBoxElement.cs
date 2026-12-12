// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using Aura.UI.Touch;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>
/// A ListBox of a layout: its rows, the one selected, the ones marked, and what it says while
/// it has none.
/// </summary>
internal sealed class ListBoxElement : AppElement
{
    /// <summary>What an app gives as the index of a row to mean every row.</summary>
    private const int EveryRow = -1;

    /// <summary>What separates the title of a row from its detail, in a row an app gives as one text.</summary>
    private const char DetailSeparator = '\t';

    private readonly TouchList _list;

    public override int SelectedIndex
    {
        get => _list.SelectedIndex;
        set => _list.SelectedIndex = value;
    }

    public ListBoxElement(string id, TouchList list) : base(id, "ListBox")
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
        TouchListRow[] rows = new TouchListRow[items.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            string item = items[i];
            int tab = item.IndexOf(DetailSeparator);
            rows[i] = tab < 0
                ? new TouchListRow(null, item, string.Empty, string.Empty)
                : new TouchListRow(null, item.Substring(0, tab), string.Empty, item.Substring(tab + 1));
        }

        _list.SetRows(rows);
    }

    public override void SetRows(IReadOnlyList<ListRow> rows)
    {
        _list.SetRows(WithIcons(rows));
    }

    public override void AddRows(IReadOnlyList<ListRow> rows)
    {
        _list.AddRows(WithIcons(rows));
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

    /// <summary>The rows an app gave, each with the frame of the skin its picture is.</summary>
    private static TouchListRow[] WithIcons(IReadOnlyList<ListRow> rows)
    {
        TouchListRow[] withIcons = new TouchListRow[rows.Count];
        for (int i = 0; i < withIcons.Length; i++)
        {
            ListRow row = rows[i];
            withIcons[i] = new TouchListRow(ListIcons.Find(row.Icon), row.Title, row.Note, row.Detail);
        }

        return withIcons;
    }
}
