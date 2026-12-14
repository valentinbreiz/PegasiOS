// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using Aura.UI;
using Aura.UI.Components;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Input;
using PegasiOS.Network;
using PegasiOS.Web;

namespace PegasiOS.Shell.Components;

/// <summary>
/// A web page on the screen. The page is loaded, run and painted by the system on a thread of
/// its own (<see cref="PageThread"/>): the view hands it the finger and the keys and shows the
/// pictures it paints, so a page at work never holds the phone. A finger taps the page and drags
/// it to scroll it. Once it was tapped, and until a finger goes down elsewhere, the keys type
/// into what has the page's focus.
/// </summary>
internal sealed class WebView : Component
{
    /// <summary>A finger that moves less than this, in pixels, taps; one that moves more drags.</summary>
    private const int TapDistance = 16;

    private const int White = unchecked((int)0xFFFFFFFF);

    private readonly INetwork _network;

    /// <summary>The lines the page wrote, which the view writes to the serial log.</summary>
    private readonly List<string> _lines = [];

    private PageThread? _page;
    private string _address;

    /// <summary>The address <see cref="AddressChanged"/> was last raised for, or the one opened first.</summary>
    private string _reportedAddress;

    /// <summary>The size the page was given last.</summary>
    private int _pageWidth;
    private int _pageHeight;

    private bool _fingerDown;
    private bool _dragging;
    private bool _focused;
    private int _fingerX;
    private int _fingerY;
    private int _lastY;

    /// <summary>The address of the page shown, after its redirects, or the one being opened.</summary>
    public string Address => _page?.Address ?? _address;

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
        _page?.Open(address);
    }

    public override void Update()
    {
        base.Update();
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        // The page starts once the view has its size: its thread lays it out at that size.
        if (_page is null)
        {
            _page = new PageThread(_network, _address, Width, Height);
            _pageWidth = Width;
            _pageHeight = Height;
        }

        PageThread page = _page;
        page.Seen();
        if (_pageWidth != Width || _pageHeight != Height)
        {
            // The screen gave the view another size (the keyboard came or went).
            page.Resize(Width, Height);
            _pageWidth = Width;
            _pageHeight = Height;
        }

        Touch(page);
        if (_focused)
        {
            Type(page);
        }

        if (page.TakeFrame(Pixels(), Width, Height))
        {
            MarkDirty();
        }

        page.TakeLines(_lines);
        foreach (string line in _lines)
        {
            Report(line);
        }

        _lines.Clear();
        string address = page.Address;
        if (address != _reportedAddress)
        {
            _reportedAddress = address;
            AddressChanged?.Invoke();
        }
    }

    public override void SetSize(int width, int height)
    {
        base.SetSize(width, height);

        // The buffer is blank at its new size (the keyboard came or went): the last picture goes
        // back in it at once, or what was under the view shows until the page paints again.
        _page?.ShowLast(Pixels(), width, height);
    }

    public override void Draw()
    {
        // The page's pictures are put into the buffer as they come.
    }

    public override void Draw(Component component)
    {
        component.GetBuffer().DrawArray(Pixels(), X, Y, Width, Height);
    }

    public override void Dispose()
    {
        _page?.Stop();
        _page = null;
        base.Dispose();
    }

    /// <summary>
    /// A finger that goes down and lifts in one place taps the page there; one that moves
    /// scrolls it by as much. Its place is in the page's viewport, which is the component.
    /// </summary>
    private void Touch(PageThread page)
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
            page.Tap(_fingerX, _fingerY);
            _focused = true;
        }
    }

    /// <summary>The keys typed since the last pass go to what has the page's focus.</summary>
    private void Type(PageThread page)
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
        }
    }

    private int[] Pixels()
    {
        return GetBuffer().GetBuffer() ?? throw new InvalidOperationException("The view has no buffer.");
    }

    private static void Report(string line)
    {
        Log.WriteString("[Web] ");
        Log.WriteString(line);
        Log.WriteString("\n");
    }
}
