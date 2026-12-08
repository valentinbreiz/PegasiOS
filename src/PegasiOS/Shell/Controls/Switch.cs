// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// An on/off switch: a tap moves the knob to the other side. The skin holds the whole switch
/// as one picture for each side, at rest and under the finger.
/// </summary>
internal sealed class Switch : TouchButton
{
    /// <summary>The width of the skin's pictures of the switch.</summary>
    public const int TrackWidth = 96;

    /// <summary>The height of the skin's pictures of the switch.</summary>
    public const int TrackHeight = 52;

    private bool _checked;

    /// <summary>Called after a tap turned the switch on or off.</summary>
    public Action? Changed { get; set; }

    /// <summary>Setting it does not call Changed.</summary>
    public bool Checked
    {
        get => _checked;
        set
        {
            if (value != _checked)
            {
                _checked = value;
                ShowSide();
            }
        }
    }

    public Switch(int x, int y, bool isChecked = false) : base(null, x, y, TrackWidth, TrackHeight, null, null)
    {
        _checked = isChecked;
        ShowSide();
    }

    protected override void OnTap()
    {
        Checked = !_checked;
        Changed?.Invoke();
    }

    /// <summary>Takes the frames of the side the knob is on.</summary>
    private void ShowSide()
    {
        if (_checked)
        {
            SetFrames("check.on.normal", "check.on.depressed");
        }
        else
        {
            SetFrames("check.off.normal", "check.off.depressed");
        }
    }
}
