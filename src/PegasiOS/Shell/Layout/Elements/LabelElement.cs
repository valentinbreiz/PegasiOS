// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Components;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>A Label of a layout: its text.</summary>
internal sealed class LabelElement : AppElement
{
    private readonly Label _label;

    public LabelElement(string id, Label label) : base(id, "Label")
    {
        _label = label;
    }

    public override void SetText(string text)
    {
        _label.Text = text;
    }

    public override string GetText()
    {
        return _label.Text;
    }
}
