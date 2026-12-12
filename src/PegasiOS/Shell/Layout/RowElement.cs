// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A Row of a Card: its text is the value on its right. Its label, on the left, is the layout's.</summary>
internal sealed class RowElement : AppElement
{
    private readonly ListRow _row;

    public RowElement(string id, ListRow row) : base(id, "Row")
    {
        _row = row;
    }

    public override void SetText(string text)
    {
        _row.Value = text;
    }

    public override string GetText()
    {
        return _row.Value;
    }
}
