// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics;
using Aura.UI;
using Aura.UI.Components;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Input;
using PegasiOS.Network;
using PegasiOS.Web;

namespace PegasiOS.Shell.Components;

/// <summary>
/// A web page on the screen: the page is loaded, run and painted by the system
/// (<see cref="WebPage"/>), a while on each pass of the shell so the phone stays responsive.
/// A finger taps the page and drags it to scroll it. Once it was tapped, and until a finger goes
/// down elsewhere, the keys type into what has the page's focus.
/// </summary>
internal sealed class WebView : Component
{
    /// <summary>The panel's pixels in one CSS pixel: a page is laid out as on a phone of 360 pixels.</summary>
    private const int PixelRatio = 2;

    /// <summary>How long the page runs on a pass of the shell, at most.</summary>
    private const int RunMilliseconds = 40;

    /// <summary>How often a page that keeps changing is painted again, at most.</summary>
    private const int PaintMilliseconds = 1000;

    /// <summary>A finger that moves less than this, in pixels, taps; one that moves more drags.</summary>
    private const int TapDistance = 16;

    /// <summary>The lines a page writes to the serial log, at most, so a busy page does not flood it.</summary>
    private const int MaxLogLines = 40;

    /// <summary>What a server is told the browser is: a phone's Chrome, so sites send their phone pages.</summary>
    private const string UserAgent = "Mozilla/5.0 (Linux; Android 14; PegasiOS) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";

    private const int White = unchecked((int)0xFFFFFFFF);

    private readonly INetwork _network;

    private WebPage? _page;
    private PhoneDocumentLoader? _loader;
    private string _address;

    /// <summary>The address <see cref="AddressChanged"/> was last raised for, or the one opened first.</summary>
    private string _reportedAddress;
    private long _opened;
    private bool _loaded;
    private bool _changed;
    private long _lastPaint;
    private int _logLines;

    private bool _fingerDown;
    private bool _dragging;
    private bool _focused;
    private int _fingerX;
    private int _fingerY;
    private int _lastY;

    /// <summary>The address of the page shown, after its redirects, or the one being opened.</summary>
    public string Address => _page is { Address.Length: > 0 } page ? page.Address : _address;

    /// <summary>The page's title, empty while it has none.</summary>
    public string Title => _page?.Title ?? string.Empty;

    /// <summary>
    /// Called when the page shown is at another address: a link was followed, a form sent, the
    /// server redirected. Opening an address calls it once the page there has come, when it is
    /// another than the one shown.
    /// </summary>
    public Action? AddressChanged { get; set; }

    /// <param name="network">The phone's network, which the page downloads with.</param>
    /// <param name="address">The address opened first.</param>
    public WebView(int x, int y, int width, int height, INetwork network, string address)
        : base(x, y, width, height)
    {
        _network = network;
        _address = address;
        _reportedAddress = address;
        Array.Fill(Pixels(), White);
    }

    /// <summary>Opens an address in place of the page shown.</summary>
    public void Open(string address)
    {
        _address = address;
        _opened = Stopwatch.GetTimestamp();
        _loaded = false;
        _page?.Open(address);
        _changed = true;
    }

    public override void Update()
    {
        base.Update();
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        WebPage page = _page ??= CreatePage();
        if (page.Width != Width || page.Height != Height)
        {
            // The screen gave the view another size (the keyboard came or went).
            page.Resize(Width, Height);
            _changed = true;
        }

        Touch(page);
        if (_focused)
        {
            Type(page);
        }

        if (page.Run(Stopwatch.Frequency * RunMilliseconds / 1000))
        {
            _changed = true;
        }

        string address = Address;
        if (address != _reportedAddress)
        {
            _reportedAddress = address;
            AddressChanged?.Invoke();
        }

        long now = Stopwatch.GetTimestamp();
        if (_changed && (!page.Busy || now - _lastPaint >= Stopwatch.Frequency * PaintMilliseconds / 1000))
        {
            page.Paint(Pixels());
            _changed = false;
            _lastPaint = now;
            MarkDirty();
            if (!_loaded && !page.Busy)
            {
                _loaded = true;
                Report($"{page.Address}: loaded in {(now - _opened) * 1000 / Stopwatch.Frequency} ms, {_loader?.Requests} requests, {_loader?.ReceivedBytes} bytes, '{page.Title}'");
            }
        }
    }

    public override void Draw()
    {
        // The page painted itself into the buffer when it changed.
    }

    public override void Draw(Component component)
    {
        component.GetBuffer().DrawArray(Pixels(), X, Y, Width, Height);
    }

    public override void Dispose()
    {
        _page?.Dispose();
        _page = null;
        base.Dispose();
    }

    private WebPage CreatePage()
    {
        long start = Stopwatch.GetTimestamp();
        _loader = new PhoneDocumentLoader(_network, UserAgent, Report);
        WebPage page = new(Width, Height, PixelRatio, _loader, UserAgent, Report);
        _opened = Stopwatch.GetTimestamp();
        page.Open(_address);
        Report($"{_address}: opened in {(Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency} ms, {Width}x{Height}");
        return page;
    }

    /// <summary>
    /// A finger that goes down and lifts in one place taps the page there; one that moves
    /// scrolls it by as much. Its place is in the page's viewport, which is the component.
    /// </summary>
    private void Touch(WebPage page)
    {
        PointerManager pointer = Gui.Pointer;
        int x = pointer.X - AbsoluteX;
        int y = pointer.Y - AbsoluteY;

        // A finger that goes down elsewhere takes the keys away from the page.
        if (pointer.IsLeftButtonPressed && !IsInside(pointer.X, pointer.Y))
        {
            _focused = false;
        }

        if (pointer.IsLeftButtonDown)
        {
            if (!_fingerDown)
            {
                if (!IsInside(pointer.X, pointer.Y))
                {
                    return;
                }

                _fingerDown = true;
                _dragging = false;
                _fingerX = x;
                _fingerY = y;
                _lastY = y;
                return;
            }

            if (!_dragging && (Math.Abs(x - _fingerX) > TapDistance || Math.Abs(y - _fingerY) > TapDistance))
            {
                _dragging = true;
            }

            if (_dragging && y != _lastY)
            {
                page.Scroll(_fingerX, _fingerY, _lastY - y);
                _lastY = y;
                _changed = true;
            }

            return;
        }

        if (!_fingerDown)
        {
            return;
        }

        _fingerDown = false;
        if (!_dragging)
        {
            page.Press(_fingerX, _fingerY);
            page.Release();
            _focused = true;
            _changed = true;
        }
    }

    /// <summary>The keys typed since the last pass go to what has the page's focus.</summary>
    private void Type(WebPage page)
    {
        while (KeyboardInput.TryGetKey(out KeyEvent key))
        {
            switch (key.Key)
            {
                case Key.Enter:
                    page.PressKey("Enter");
                    break;
                case Key.Backspace:
                    page.PressKey("Backspace");
                    break;
                default:
                    if (key.KeyChar >= ' ')
                    {
                        page.Type(key.KeyChar.ToString());
                    }

                    break;
            }

            _changed = true;
        }
    }

    private int[] Pixels()
    {
        return GetBuffer().GetBuffer() ?? throw new InvalidOperationException("The view has no buffer.");
    }

    private void Report(string line)
    {
        if (_logLines >= MaxLogLines)
        {
            return;
        }

        _logLines++;
        Log.WriteString("[Web] ");
        Log.WriteString(line);
        Log.WriteString("\n");
    }
}
