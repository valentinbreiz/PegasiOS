// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using Aura.UI.Touch;
using PegasiOS.Apps;
using PegasiOS.Apps.Interfaces;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>
/// A TextArea of a layout: the text of many lines it holds, which a finger and a keyboard
/// change. It takes as long a text as a text file the storage reads, and the storage puts a
/// file's text in it, and writes it back, without the text passing through the app.
/// </summary>
internal sealed class TextAreaElement : AppElement
{
    private readonly TextArea _area;

    /// <summary>The text came from a file whose lines end with a carriage return and a line feed.</summary>
    private bool _windowsLines;

    public override int MaxTextBytes => StorageInterface.MaxTextBytes;

    public override string FileText
    {
        get => _windowsLines ? LineEnds.ToWindowsLines(_area.Text) : _area.Text;
        set
        {
            _windowsLines = LineEnds.HasWindowsLines(value);
            _area.Text = _windowsLines ? LineEnds.ToLineFeeds(value) : value;
        }
    }

    public TextAreaElement(string id, TextArea area) : base(id, "TextArea")
    {
        _area = area;
    }

    /// <summary>Replaces the text: the caret goes to its start, and the area to its top. The text's lines end with a line feed.</summary>
    public override void SetText(string text)
    {
        _area.Text = text;
        _windowsLines = false;
    }

    public override string GetText()
    {
        return _area.Text;
    }
}
