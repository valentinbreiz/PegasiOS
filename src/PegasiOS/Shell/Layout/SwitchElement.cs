// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A Switch of a Row: whether it is on.</summary>
internal sealed class SwitchElement : AppElement
{
    private readonly Switch _switch;

    public override bool IsChecked
    {
        get => _switch.Checked;
        set => _switch.Checked = value;
    }

    public SwitchElement(string id, Switch control) : base(id, "Switch")
    {
        _switch = control;
    }
}
