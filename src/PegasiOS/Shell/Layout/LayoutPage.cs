// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using Aura.UI.Components;
using Aura.UI.Layout;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// A page of a layout: elements of the screen that are shown together, in place of the ones
/// of the page shown before. A screen with pages shows one at a time.
/// </summary>
internal sealed class LayoutPage
{
    /// <summary>What places the page's elements, one under the other, in the screen's stack.</summary>
    public StackNode Node { get; }

    /// <summary>The components of the page's elements.</summary>
    public List<Component> Components { get; } = [];

    /// <summary>
    /// What the top of the screen says while the page is shown, null for the screen's own
    /// title.
    /// </summary>
    public string? Title { get; set; }

    public LayoutPage(StackNode node, string? title)
    {
        Node = node;
        Title = title;
    }
}
