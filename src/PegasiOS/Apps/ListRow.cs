// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Apps;

/// <summary>
/// A row an app gives a list: a title, and what may go with it. The "list-row" record of
/// apps/sdk/wit/pegasi.wit.
/// </summary>
internal readonly struct ListRow
{
    /// <summary>The picture on the left of the row.</summary>
    public RowIcon Icon { get; }

    public string Title { get; }

    /// <summary>A second line under the title, dimmer. Empty for none.</summary>
    public string Note { get; }

    /// <summary>What the right of the row says, dimmer. Empty for nothing.</summary>
    public string Detail { get; }

    public ListRow(RowIcon icon, string title, string note, string detail)
    {
        Icon = icon;
        Title = title;
        Note = note;
        Detail = detail;
    }
}
