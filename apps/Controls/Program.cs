// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Sdk;

namespace Controls;

/// <summary>
/// Controls: the controls a layout can hold, each one working. The screen is Controls.xml;
/// this class answers its events. A row shows what the slider and the button last did, and
/// the log has a line for each event.
/// </summary>
internal static class Program
{
    private static Element s_switch;
    private static Element s_slider;
    private static Element s_sliderRow;
    private static Element s_tapsRow;
    private static Element s_text;

    private static int s_taps;

    /// <summary>What the system calls once, when the app is loaded.</summary>
    public static void Start()
    {
        s_switch = App.Find("switch");
        s_slider = App.Find("slider");
        s_sliderRow = App.Find("sliderValue");
        s_tapsRow = App.Find("taps");
        s_text = App.Find("text");

        // The knob is where the layout puts it.
        s_sliderRow.SetText(s_slider.Value.ToString());

        App.On("switched", OnSwitched);
        App.On("slid", OnSlid);
        App.On("tapped", OnTapped);
        App.On("kitButton", () => App.Log("kit button"));
        App.On("entered", () => App.Log($"text {s_text.GetText()}"));
    }

    private static void OnSwitched()
    {
        App.Log(s_switch.Checked ? "switch on" : "switch off");
    }

    private static void OnSlid()
    {
        int value = s_slider.Value;
        s_sliderRow.SetText(value.ToString());
        App.Log($"slider {value}");
    }

    private static void OnTapped()
    {
        s_taps++;
        s_tapsRow.SetText(s_taps.ToString());
        App.Log($"taps {s_taps}");
    }
}
