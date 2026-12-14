// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.WebPlatform.Dom;
using Meziantou.Framework.WebPlatform.Imaging;
using Meziantou.Framework.WebPlatform.JavaScript;

namespace PegasiOS.Web;

/// <summary>
/// A web page, as Meziantou.Framework.WebPlatform loads, runs and paints it: its HTML, CSS and
/// scripts. The phone drives it: <see cref="Run"/> runs what the page has to do for a while,
/// and <see cref="Paint"/> draws what it shows into pixels the panel takes.
/// </summary>
internal sealed class WebPage : IDisposable
{
    /// <summary>The most a script runs before the engine stops it.</summary>
    private static readonly TimeSpan s_scriptTimeout = TimeSpan.FromSeconds(30);

    private readonly JavaScriptScriptEngine _scripts;
    private readonly BrowsingContext _context;
    private readonly int _pixelRatio;

    /// <summary>The finger, a touch pointer of the page, made the first time it goes down.</summary>
    private PointerInput? _finger;

    /// <summary>The pixels of the last screenshot, kept for the next one.</summary>
    private Rgba32[] _shot = [];

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>The page's title, empty while it has none.</summary>
    public string Title => _context.Document?.Title ?? string.Empty;

    /// <summary>The address of the page shown, after its redirects.</summary>
    public string Address => _context.Document?.Url ?? string.Empty;

    /// <summary>
    /// Whether the page has something to do now (a task, a timer that is due) or waits for a
    /// download, which queues a task once it is whole.
    /// </summary>
    public bool Busy => _context.EventLoop.HasPendingWork || _context.EventLoop.HasPendingOperations;

    /// <param name="width">The width of the page's viewport, in the panel's pixels.</param>
    /// <param name="height">The height of the page's viewport, in the panel's pixels.</param>
    /// <param name="pixelRatio">The panel's pixels in one CSS pixel: a phone's page is laid out at its width divided by it.</param>
    /// <param name="loader">What the page's documents, styles, scripts and images are downloaded with.</param>
    /// <param name="userAgent">What the page is told the browser is.</param>
    /// <param name="log">Takes a line for each script error and each line a script writes to the console.</param>
    public WebPage(int width, int height, int pixelRatio, DocumentLoader loader, string userAgent, Action<string> log)
    {
        Width = width;
        Height = height;
        _pixelRatio = pixelRatio;
        _scripts = new JavaScriptScriptEngine(new JavaScriptScriptEngineOptions { Timeout = s_scriptTimeout });
        _context = new BrowsingContext(new BrowsingContextOptions
        {
            DocumentLoader = loader,
            ScriptEngine = _scripts,
            RenderingBackend = new ImagingRenderingBackend(),
            Viewport = new ViewportOptions
            {
                Width = width / pixelRatio,
                Height = height / pixelRatio,
                DevicePixelRatio = pixelRatio,
                IsMobile = true,
                HasTouch = true,
                MaxTouchPoints = 1
            },
            UserAgent = userAgent,
            ConsoleMessage = (_, message) => log($"console: {message.Text}"),
            UnhandledScriptError = (_, error) => log($"script error: {error.Message}")
        });
    }

    /// <summary>Gives the page's viewport another size, in the panel's pixels: the page is laid out again.</summary>
    public void Resize(int width, int height)
    {
        Width = width;
        Height = height;
        _context.Viewport = _context.Viewport with { Width = width / _pixelRatio, Height = height / _pixelRatio };
    }

    /// <summary>Starts loading an address. The page loads as <see cref="Run"/> is called.</summary>
    public void Open(string address)
    {
        _context.Navigate(address);
    }

    /// <summary>
    /// Runs the page's tasks and the timers that are due, one after the other, until none is left
    /// or the time given is spent. Returns whether one ran, which is when the page may show
    /// something else.
    /// </summary>
    /// <param name="budget">How long it may run, in <see cref="Stopwatch"/> ticks.</param>
    public bool Run(long budget)
    {
        long end = Stopwatch.GetTimestamp() + budget;
        DomEventLoop loop = _context.EventLoop;
        loop.PerformMicrotaskCheckpoint();
        loop.PromoteDueTimers();

        bool ran = false;
        while (loop.RunTask())
        {
            ran = true;
            loop.PromoteDueTimers();
            if (Stopwatch.GetTimestamp() >= end)
            {
                break;
            }
        }

        return ran;
    }

    /// <summary>A finger goes down at that point of the viewport, in the panel's pixels.</summary>
    public void Press(int x, int y)
    {
        PointerInput finger = Finger();
        finger.Move(x / (double)_pixelRatio, y / (double)_pixelRatio);
        finger.Down();
    }

    /// <summary>The finger that is down moves to that point of the viewport, in the panel's pixels.</summary>
    public void Drag(int x, int y)
    {
        Finger().Move(x / (double)_pixelRatio, y / (double)_pixelRatio);
    }

    /// <summary>The finger that is down lifts: a press and a release in one place are a tap, a click for the page.</summary>
    public void Release()
    {
        Finger().Up();
    }

    /// <summary>
    /// Scrolls the page under that point by a distance in the panel's pixels: a positive one
    /// shows what is further down.
    /// </summary>
    public void Scroll(int x, int y, int distance)
    {
        _context.Input.Wheel(x / (double)_pixelRatio, y / (double)_pixelRatio, 0, distance / (double)_pixelRatio);
    }

    /// <summary>Types text in the element that has the focus.</summary>
    public void Type(string text)
    {
        _context.Input.Keyboard.Type(text);
    }

    /// <summary>Presses a key and releases it: "Enter", "Backspace", "ArrowLeft"...</summary>
    public void PressKey(string key)
    {
        _context.Input.Keyboard.Press(key);
    }

    /// <summary>Paints what the page shows into pixels of 0xAARRGGBB, a row after the other.</summary>
    /// <param name="pixels">Takes <see cref="Width"/> times <see cref="Height"/> pixels.</param>
    public void Paint(int[] pixels)
    {
        using Image<Rgba32> shot = _context.TakeScreenshot();
        ImageFrame<Rgba32> frame = shot.Frames[0];
        if (_shot.Length < frame.Width * frame.Height)
        {
            _shot = new Rgba32[frame.Width * frame.Height];
        }

        frame.CopyPixelDataTo(_shot);
        int width = Math.Min(frame.Width, Width);
        int height = Math.Min(frame.Height, Height);
        for (int y = 0; y < height; y++)
        {
            int from = y * frame.Width;
            int to = y * Width;
            for (int x = 0; x < width; x++)
            {
                Rgba32 color = _shot[from + x];
                pixels[to + x] = (int)(0xFF000000u | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B);
            }
        }
    }

    public void Dispose()
    {
        _context.Dispose();
        _scripts.Dispose();
    }

    private PointerInput Finger()
    {
        return _finger ??= _context.Input.CreatePointer("touch");
    }
}
