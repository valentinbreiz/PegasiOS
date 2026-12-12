// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Components;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout;

/// <summary>An AuraButton of a layout, a button of the UI kit as Aura draws it: its text.</summary>
internal sealed class AuraButtonElement : AppElement
{
    private readonly Button _button;

    public AuraButtonElement(string id, Button button) : base(id, "AuraButton")
    {
        _button = button;
    }

    public override void SetText(string text)
    {
        if (text != _button.Text)
        {
            _button.Text = text;
            _button.MarkDirty();
        }
    }

    public override string GetText()
    {
        return _button.Text;
    }
}
