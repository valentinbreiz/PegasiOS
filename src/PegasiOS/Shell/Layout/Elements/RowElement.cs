// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Touch;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>A Row of a Card: its text is the value on its right. Its label, on the left, is the layout's.</summary>
internal sealed class RowElement : AppElement
{
    private readonly CardRow _row;

    public RowElement(string id, CardRow row) : base(id, "Row")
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
