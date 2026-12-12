// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>
/// A Page of a layout: showing it puts it in place of the page shown, and its text is the
/// title the screen has while it is.
/// </summary>
internal sealed class PageElement : AppElement
{
    private readonly AppLayout _layout;
    private readonly LayoutPage _page;

    public PageElement(string id, AppLayout layout, LayoutPage page) : base(id, "Page")
    {
        _layout = layout;
        _page = page;
    }

    public override void SetText(string text)
    {
        _page.Title = text;
    }

    public override string GetText()
    {
        return _page.Title ?? _layout.Title;
    }

    /// <exception cref="AppException">The page was asked to hide: a screen with pages always shows one.</exception>
    public override void SetShown(bool shown)
    {
        if (!shown)
        {
            throw new AppException($"Page '{Id}' cannot be hidden: showing another page takes its place.");
        }

        _layout.ShowPage(_page);
    }
}
