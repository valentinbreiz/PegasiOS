// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A Button of a layout: its text.</summary>
internal sealed class ButtonElement : AppElement
{
    private readonly TouchButton _button;

    public ButtonElement(string id, TouchButton button) : base(id, "Button")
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
