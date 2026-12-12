// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;

namespace PegasiOS.Sdk;

/// <summary>
/// An element of the app's layout, which <see cref="App.Find" /> gives. Asking an element for
/// what it does not have (the rows of a Label) stops the app.
/// </summary>
public readonly struct Element
{
    private readonly uint _number;

    /// <summary>The row selected in a ListBox, from 0, or -1 for none. Setting it raises no event.</summary>
    public int SelectedIndex
    {
        get => AppImports.SelectedIndex(_number);
        set => AppImports.Select(_number, value);
    }

    /// <summary>Whether a Switch is on. Setting it raises no event.</summary>
    public bool Checked
    {
        get => AppImports.Checked(_number);
        set => AppImports.SetChecked(_number, value);
    }

    /// <summary>
    /// Where the knob of a Slider is, from 0 to 100. A value outside is brought back to the
    /// nearest. Setting it raises no event.
    /// </summary>
    public int Value
    {
        get => AppImports.Value(_number);
        set => AppImports.SetValue(_number, value);
    }

    /// <summary>The buttons of a GamePad that are held now, by a finger or by a key.</summary>
    public PadButtons Buttons => AppImports.Buttons(_number);

    internal Element(uint number)
    {
        _number = number;
    }

    /// <summary>
    /// Sets what a Label, a Button or an AuraButton says, the value on the right of a Row, or
    /// the text a TextBox holds.
    /// </summary>
    public void SetText(string text)
    {
        AppImports.SetText(_number, text);
    }

    /// <summary>What <see cref="SetText" /> sets, as it is now: in a TextBox, what was typed.</summary>
    public string GetText()
    {
        return AppImports.Text(_number);
    }

    /// <summary>
    /// Sets the rows of a ListBox. In a row, a tab separates the title, on the left, from the
    /// detail, on the right. It clears the selection.
    /// </summary>
    public void SetItems(List<string> items)
    {
        AppImports.SetItems(_number, items.ToArray());
    }

    /// <summary>
    /// Runs frames of the cartridge of a Wasm4, six at most, with those buttons held on its
    /// gamepad, and shows the screen the last one left. A cartridge is written for 60 frames
    /// a second. One that stops, or takes too long over a frame, stops the app. The package
    /// asks for it with &lt;Uses interface="wasm4" /&gt;.
    /// </summary>
    public void RunFrames(int frames, Wasm4Buttons buttons)
    {
        Wasm4Imports.Run(_number, (uint)frames, buttons);
    }
}
