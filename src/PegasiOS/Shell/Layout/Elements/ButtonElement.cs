// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Touch;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>A Button of a layout: its text, and how far what it started is.</summary>
internal sealed class ButtonElement : AppElement
{
    private readonly ProgressButton _button;

    public ButtonElement(string id, ProgressButton button) : base(id, "Button")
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

    public override void SetProgress(int hundredths)
    {
        _button.Progress = hundredths < 0 ? ProgressButton.None : hundredths;
    }
}
