// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Shell.Controls;

/// <summary>A panel that groups rows and controls on a screen: the skin's frame of a list.</summary>
internal sealed class Card : Container
{
    public Card(int x, int y, int width, int height) : base(x, y, width, height, "list")
    {
    }

    /// <summary>
    /// A card of rows, one under the other, as wide as the card and as tall as its rows.
    /// </summary>
    public static Card OfRows(int width, params ListRow[] rows)
    {
        Card card = new(0, 0, width, rows.Length * ListRow.RowHeight);
        for (int i = 0; i < rows.Length; i++)
        {
            ListRow row = rows[i];
            row.Y = i * ListRow.RowHeight;
            row.ShowSeparator = i < rows.Length - 1;
            card.AddChild(row);
        }

        return card;
    }
}
