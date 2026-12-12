// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A TextField of a Dialog of a layout: the text it holds, which a keyboard changes.</summary>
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
