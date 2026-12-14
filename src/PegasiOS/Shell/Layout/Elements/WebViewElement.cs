// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Apps;
using PegasiOS.Shell.Components;

namespace PegasiOS.Shell.Layout.Elements;

/// <summary>
/// A WebView of a layout: a web page the system loads, runs and paints. Its text is the address
/// of the page: setting it opens another page, reading it gives the one shown, after its
/// redirects.
/// </summary>
internal sealed class WebViewElement : AppElement
{
    private readonly WebView _view;

    public WebViewElement(string id, WebView view) : base(id, "WebView")
    {
        _view = view;
    }

    public override void SetText(string text)
    {
        _view.Open(text);
    }

    public override string GetText()
    {
        return _view.Address;
    }
}
