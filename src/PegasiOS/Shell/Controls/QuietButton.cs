// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Shell.Controls;

/// <summary>
/// A button that does not ask for the eye: the second button of a dialog, beside the one that
/// goes on.
/// </summary>
internal sealed class QuietButton : TouchButton
{
    public QuietButton(string text, int x, int y, int width, int height)
        : base(text, x, y, width, height, "button.quiet.normal", "button.quiet.pressed")
    {
    }
}
