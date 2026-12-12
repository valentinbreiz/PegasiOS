// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Components;
using Aura.UI.Touch;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>
/// A Label of a layout: its text. One that wraps shows a text longer than the screen is wide
/// on several lines.
/// </summary>
internal sealed class LabelElement : AppElement
{
    /// <summary>The most lines a label that wraps shows: what is past them is left out.</summary>
    public const int MaxLines = 12;

    private readonly Label _label;

    /// <summary>How many characters a line of a label that wraps has room for, 0 for a label that does not.</summary>
    private readonly int _columns;

    /// <summary>The text as the app's code gave it, before it was cut into lines.</summary>
    private string _text;

    /// <param name="id">The element's id.</param>
    /// <param name="label">The component that shows the text.</param>
    /// <param name="text">What the label says at first.</param>
    /// <param name="columns">How many characters a line has room for, for a label that wraps. 0 for one that does not.</param>
    public LabelElement(string id, Label label, string text, int columns) : base(id, "Label")
    {
        _label = label;
        _columns = columns;
        _text = text;
    }

    /// <summary>A text as a label shows it: cut into the lines the screen has room for when the label wraps.</summary>
    /// <param name="columns">How many characters a line has room for. 0 leaves the text as it is.</param>
    public static string Lines(string text, int columns)
    {
        return columns > 0 ? string.Join('\n', TextLines.Wrap(text, columns, MaxLines)) : text;
    }

    public override void SetText(string text)
    {
        _text = text;
        _label.Text = Lines(text, _columns);
    }

    public override string GetText()
    {
        return _text;
    }
}
