// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using System.Drawing;
using Aura.UI.Touch;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>A Swatches of a layout: its colors, and the one chosen.</summary>
internal sealed class SwatchesElement : AppElement
{
    private readonly Swatches _swatches;

    public override int SelectedIndex
    {
        get => _swatches.SelectedIndex;
        set => _swatches.SelectedIndex = value;
    }

    public SwatchesElement(string id, Swatches swatches) : base(id, "Swatches")
    {
        _swatches = swatches;
    }

    /// <exception cref="AppException">More colors than the grid has room for.</exception>
    public override void SetColors(IReadOnlyList<int> colors)
    {
        if (colors.Count > _swatches.Capacity)
        {
            throw new AppException($"Swatches '{Id}' has room for {_swatches.Capacity} colors, and was given {colors.Count}.");
        }

        Color[] shown = new Color[colors.Count];
        for (int i = 0; i < shown.Length; i++)
        {
            int rgb = colors[i];
            shown[i] = Color.FromArgb(0xFF, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        _swatches.SetColors(shown);
    }
}
