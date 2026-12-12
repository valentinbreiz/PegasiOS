// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A CommandBar of a layout: whether it is shown.</summary>
internal sealed class CommandBarElement : AppElement
{
    private readonly AppLayout _layout;
    private readonly CommandBar _bar;

    public CommandBarElement(string id, AppLayout layout, CommandBar bar) : base(id, "CommandBar")
    {
        _layout = layout;
        _bar = bar;
    }

    public override void SetShown(bool shown)
    {
        _layout.SetShown(_bar, shown);
    }
}
