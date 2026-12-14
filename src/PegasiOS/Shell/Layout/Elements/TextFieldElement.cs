// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Touch;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>A TextField of a layout, on the screen or in a Dialog: the text it holds, which a keyboard changes.</summary>
internal sealed class TextFieldElement : AppElement
{
    private readonly TextField _field;

    public TextFieldElement(string id, TextField field) : base(id, "TextField")
    {
        _field = field;
    }

    public override void SetText(string text)
    {
        _field.Text = text;
    }

    public override string GetText()
    {
        return _field.Text;
    }
}
