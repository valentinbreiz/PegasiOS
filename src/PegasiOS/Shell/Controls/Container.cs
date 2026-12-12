// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Drawing;
using Aura.UI.Components;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// A component that owns the components on it: it updates them, and when one of them changed it
/// draws its frame again and all of them over it. The kit draws a component into its parent
/// but leaves the parent to say when; this is the shell's answer, the same for a bar, a card and
/// a whole screen.
/// </summary>
internal class Container : Component
{
    /// <param name="frame">
    /// The frame of the shell's skin drawn under the components, null for nothing under them.
    /// </param>
    public Container(int x, int y, int width, int height, string? frame = null) : base(x, y, width, height)
    {
        if (frame is not null)
        {
            SetNormalFrame(ShellSkin.GetFrame(frame));
        }
    }

    /// <summary>Updates the visible children. A container has no look of its own under the pointer.</summary>
    public override void Update()
    {
        for (int i = 0; i < Children.Count; i++)
        {
            Component child = Children[i];
            if (child.Visible)
            {
                child.Update();
            }
        }
    }

    /// <summary>
    /// Marks the container as changed when anything on it changed, however deep. The shell calls
    /// it on its root containers once the frame's updates are done, before the frame is drawn.
    /// </summary>
    /// <returns>True when the container has to be drawn again.</returns>
    public virtual bool RefreshDirty()
    {
        bool dirty = IsDirty() || ForceDirty;
        for (int i = 0; i < Children.Count; i++)
        {
            Component child = Children[i];
            if (!child.Visible)
            {
                continue;
            }

            if (child is Container container)
            {
                dirty |= container.RefreshDirty();
            }
            else
            {
                dirty |= child.IsDirty() || child.ForceDirty;
            }
        }

        if (dirty)
        {
            MarkDirty();
        }

        return dirty;
    }

    public override void Draw()
    {
        Clear(Color.Transparent);
        DrawFrame(Frame, 0, 0, Width, Height);
        DrawBackground();

        for (int i = 0; i < Children.Count; i++)
        {
            Component child = Children[i];
            if (child.Visible)
            {
                child.Draw(this);
                child.MarkCleaned();
            }
        }
    }

    /// <summary>Draws what sits under the children, over the container's frame. Nothing by default.</summary>
    protected virtual void DrawBackground()
    {
    }
}
