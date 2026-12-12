// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A Dialog of a layout: what it says under its title, and whether it is open.</summary>
internal sealed class DialogElement : AppElement
{
    private readonly AppLayout _layout;
    private readonly Dialog _dialog;

    public DialogElement(string id, AppLayout layout, Dialog dialog) : base(id, "Dialog")
    {
        _layout = layout;
        _dialog = dialog;
    }

    public override void SetText(string text)
    {
        _dialog.Message = text;
    }

    public override string GetText()
    {
        return _dialog.Message;
    }

    public override void SetShown(bool shown)
    {
        if (shown)
        {
            _layout.Open(_dialog);
        }
        else
        {
            _layout.Close(_dialog);
        }
    }
}
