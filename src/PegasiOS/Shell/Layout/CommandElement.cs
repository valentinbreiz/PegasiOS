// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A Command of a CommandBar of a layout: the word under its picture, and whether it can be tapped.</summary>
internal sealed class CommandElement : AppElement
{
    private readonly Command _command;

    public CommandElement(string id, Command command) : base(id, "Command")
    {
        _command = command;
    }

    public override void SetText(string text)
    {
        _command.Text = text;
    }

    public override string GetText()
    {
        return _command.Text;
    }

    public override void SetEnabled(bool enabled)
    {
        _command.IsEnabled = enabled;
    }
}
