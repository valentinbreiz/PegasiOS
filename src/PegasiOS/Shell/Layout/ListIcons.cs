// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Skin;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// The pictures a row of a list can have on its left, each a frame of the shell's skin
/// ("list.icon.folder").
/// </summary>
internal static class ListIcons
{
    private const string FramePrefix = "list.icon.";

    /// <summary>What ends the name of each picture's frame, in the order of <see cref="RowIcon"/> after None.</summary>
    private static readonly string[] s_names = ["folder", "file", "document", "music", "picture", "text", "video", "app", "personalization", "time", "network"];

    /// <summary>The frames, in the order of the names. Read from the skin the first time one is asked for.</summary>
    private static Frame[]? s_frames;

    /// <summary>The frame of a picture, null for <see cref="RowIcon.None"/>.</summary>
    public static Frame? Find(RowIcon icon)
    {
        int index = (int)icon - 1;
        if (index < 0 || index >= s_names.Length)
        {
            return null;
        }

        Frame[] frames = s_frames ??= Load();
        return frames[index];
    }

    private static Frame[] Load()
    {
        Frame[] frames = new Frame[s_names.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = ShellSkin.GetFrame(FramePrefix + s_names[i]);
        }

        return frames;
    }
}
