// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Skin;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// The pictures a command of a command bar can show, each a frame of the shell's skin
/// ("button.command.delete"). A layout names one by the last part of the frame's name.
/// </summary>
internal static class CommandGlyphs
{
    private const string FramePrefix = "button.command.";

    private static readonly string[] s_names = ["new-folder", "select", "select-all", "sort", "delete", "rename", "cancel", "set-up", "refresh", "save", "add"];

    /// <summary>The picture of that name, null when the system has none.</summary>
    public static Frame? Find(string name)
    {
        for (int i = 0; i < s_names.Length; i++)
        {
            if (s_names[i] == name)
            {
                return ShellSkin.GetFrame(FramePrefix + name);
            }
        }

        return null;
    }
}
