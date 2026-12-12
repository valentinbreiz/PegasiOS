// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Components;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout;

/// <summary>A TextBox of a layout, the UI kit's: the text it holds, which a keyboard changes.</summary>
internal sealed class TextBoxElement : AppElement
{
    private readonly TextBox _box;

    public TextBoxElement(string id, TextBox box) : base(id, "TextBox")
    {
        _box = box;
    }

    public override void SetText(string text)
    {
        if (text != _box.Text)
        {
            _box.Text = text;
            _box.MarkDirty();
        }
    }

    public override string GetText()
    {
        return _box.Text;
    }
}
