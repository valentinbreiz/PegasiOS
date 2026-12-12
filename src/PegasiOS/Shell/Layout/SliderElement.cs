// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Controls;

namespace PegasiOS.Shell.Layout;

/// <summary>A Slider of a layout: where its knob is.</summary>
internal sealed class SliderElement : AppElement
{
    private readonly TouchSlider _slider;

    public override int Value
    {
        get => _slider.Value;
        set => _slider.Value = value;
    }

    public SliderElement(string id, TouchSlider slider) : base(id, "Slider")
    {
        _slider = slider;
    }
}
