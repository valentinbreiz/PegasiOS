// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using PegasiOS.Network;

namespace PegasiOS.Web;

/// <summary>
/// A web page on a thread of its own. Its scripts, its layout and its paint run there, never on
/// the shell's loop, which only hands it the finger and the keys and takes the pictures it
/// paints: a script that runs for seconds leaves the phone answering. The two threads meet in
/// this class alone, under its lock. What the shell asks of the page waits in a queue until the
/// page's thread takes it, and a picture the page painted waits in a slot until the shell takes
/// it; three pictures go round, so neither side waits for the other to finish with one.
/// </summary>
internal sealed class PageThread
{
    /// <summary>The stack of the page's thread: a script and a layout recurse deep.</summary>
    private const int StackBytes = 4 * 1024 * 1024;

    /// <summary>The panel's pixels in one CSS pixel: a page is laid out as on a phone of 360 pixels.</summary>
    private const int PixelRatio = 2;

    /// <summary>How long the page runs its tasks before it takes what the shell handed it again.</summary>
    private const int RunMilliseconds = 40;

    /// <summary>How often a page that keeps changing is painted again, at most.</summary>
    private const int PaintMilliseconds = 1000;

    /// <summary>
    /// How long the thread waits when the page has nothing to do, for a timer of the page that
    /// may be due by then: what the shell hands the page and a download that is whole wake it
    /// at once.
    /// </summary>
    private const int IdleMilliseconds = 10;

    /// <summary>
    /// How long the view may go without being shown before the page stops running: the app is
    /// behind another one, and its page waits, as it did when it ran on the shell's loop.
    /// </summary>
    private const int HiddenMilliseconds = 500;

    /// <summary>How long the thread sleeps between two looks while the view is not shown.</summary>
    private const int HiddenSleepMilliseconds = 100;

    /// <summary>The lines the page writes to the serial log, at most, so a busy page does not flood it.</summary>
    private const int MaxLines = 40;

    /// <summary>What a view shows where no picture of the page is yet: white, as a page is by default.</summary>
    private const int Blank = unchecked((int)0xFFFFFFFF);

    /// <summary>What a server is told the browser is: a phone's Chrome, so sites send their phone pages.</summary>
    private const string UserAgent = "Mozilla/5.0 (Linux; Android 14; PegasiOS) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";

    private readonly object _gate = new();
    private readonly PhoneDocumentLoader _loader;
    private readonly int _width;
    private readonly int _height;

    /// <summary>What the shell handed the page and it did not take yet. Under the lock.</summary>
    private List<Action<WebPage>> _handed = [];

    /// <summary>The page thread's list, swapped with <see cref="_handed"/> when it takes them.</summary>
    private List<Action<WebPage>> _taken = [];

    /// <summary>Lines for the serial log, which the shell writes. Under the lock.</summary>
    private readonly List<string> _lines = [];
    private int _lineCount;

    /// <summary>The last picture painted, which the shell did not take yet when <see cref="_fresh"/>. Under the lock.</summary>
    private PageFrame _ready = new();
    private bool _fresh;

    /// <summary>The picture the shell shows. The shell's.</summary>
    private PageFrame _shown = new();

    /// <summary>The picture the page paints next. The page thread's, as are the fields under it.</summary>
    private PageFrame _painting = new();
    private bool _changed = true;
    private long _lastPaint;
    private long _opened;
    private bool _loaded;

    private volatile bool _stopping;
    private volatile string _address;
    private volatile string _title = string.Empty;

    /// <summary>When the shell last showed the view, as <see cref="Environment.TickCount64"/>.</summary>
    private long _seen;

    /// <summary>The address of the page shown, after its redirects, or the one being opened first.</summary>
    public string Address => _address;

    /// <summary>The page's title, empty while it has none.</summary>
    public string Title => _title;

    /// <summary>Starts the thread, which makes the page and opens the address.</summary>
    /// <param name="network">The phone's network, which the page downloads with.</param>
    /// <param name="address">The address opened first.</param>
    /// <param name="width">The width of the page's viewport, in the panel's pixels.</param>
    /// <param name="height">The height of the page's viewport, in the panel's pixels.</param>
    public PageThread(INetwork network, string address, int width, int height)
    {
        _address = address;
        _width = width;
        _height = height;
        _seen = Environment.TickCount64;
        _loader = new PhoneDocumentLoader(network, UserAgent, Post) { Downloaded = Wake };
        new Thread(Run, StackBytes).Start();
    }

    /// <summary>The shell shows the view: the page runs as long as it is called once in a while.</summary>
    public void Seen()
    {
        Volatile.Write(ref _seen, Environment.TickCount64);
    }

    /// <summary>Opens an address in place of the page shown.</summary>
    public void Open(string address)
    {
        Hand(page =>
        {
            _opened = Stopwatch.GetTimestamp();
            _loaded = false;
            page.Open(address);
        });
    }

    /// <summary>Gives the page's viewport another size, in the panel's pixels.</summary>
    public void Resize(int width, int height)
    {
        Hand(page => page.Resize(width, height));
    }

    /// <summary>A finger goes down and lifts at that point of the viewport, in the panel's pixels.</summary>
    public void Tap(int x, int y)
    {
        Hand(page =>
        {
            page.Press(x, y);
            page.Release();
        });
    }

    /// <summary>Scrolls the page under that point by a distance in the panel's pixels.</summary>
    public void Scroll(int x, int y, int distance)
    {
        Hand(page => page.Scroll(x, y, distance));
    }

    /// <summary>Types text in the element that has the focus.</summary>
    public void Type(string text)
    {
        Hand(page => page.Type(text));
    }

    /// <summary>Presses a key and releases it: "Enter", "Backspace"...</summary>
    public void PressKey(string key)
    {
        Hand(page => page.PressKey(key));
    }

    /// <summary>
    /// Puts the last picture the page painted into the view's pixels, when the shell did not
    /// take it yet: rows and columns past the smaller of the two sizes are left as they are.
    /// </summary>
    /// <returns>True when there was a new picture.</returns>
    public bool TakeFrame(int[] pixels, int width, int height)
    {
        lock (_gate)
        {
            if (!_fresh)
            {
                return false;
            }

            (_shown, _ready) = (_ready, _shown);
            _fresh = false;
        }

        Copy(_shown, pixels, width, height);
        return true;
    }

    /// <summary>
    /// Puts the last picture the shell took into pixels a view got with another size, which are
    /// blank: the page paints at that size on its thread, maybe once a script is done. What the
    /// picture does not cover is white until then.
    /// </summary>
    public void ShowLast(int[] pixels, int width, int height)
    {
        Array.Fill(pixels, Blank);
        Copy(_shown, pixels, width, height);
    }

    /// <summary>Copies a picture to the top left of the pixels, as much of it as fits.</summary>
    private static void Copy(PageFrame frame, int[] pixels, int width, int height)
    {
        int columns = Math.Min(width, frame.Width);
        int rows = Math.Min(height, frame.Height);
        for (int y = 0; y < rows; y++)
        {
            Array.Copy(frame.Pixels, y * frame.Width, pixels, y * width, columns);
        }
    }

    /// <summary>Moves the lines the page wrote since the last call into a list.</summary>
    public void TakeLines(List<string> lines)
    {
        lock (_gate)
        {
            lines.AddRange(_lines);
            _lines.Clear();
        }
    }

    /// <summary>
    /// Ends the page: the thread drops it once the task it runs returns, and the downloads that
    /// wait are not made.
    /// </summary>
    public void Stop()
    {
        _stopping = true;
        _loader.Stop();
        Wake();
    }

    private static long Milliseconds(long ticks)
    {
        return ticks * 1000 / Stopwatch.Frequency;
    }

    private void Hand(Action<WebPage> input)
    {
        lock (_gate)
        {
            _handed.Add(input);
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>Ends the page thread's wait: a download it waited for is whole. Any thread.</summary>
    private void Wake()
    {
        lock (_gate)
        {
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>Writes a line to the serial log, through the shell. Any thread.</summary>
    private void Post(string line)
    {
        lock (_gate)
        {
            if (_lineCount >= MaxLines)
            {
                return;
            }

            _lineCount++;
            _lines.Add(line);
        }
    }

    private void Run()
    {
        WebPage? page = null;
        try
        {
            long start = Stopwatch.GetTimestamp();
            page = new WebPage(_width, _height, PixelRatio, _loader, UserAgent, Post);
            _opened = Stopwatch.GetTimestamp();
            page.Open(_address);
            Post($"{_address}: opened in {Milliseconds(Stopwatch.GetTimestamp() - start)} ms, {_width}x{_height}");
            Loop(page);
        }
        catch (Exception ex)
        {
            // The picture shown stays the last one painted.
            Post($"the page stopped: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            page?.Dispose();
            _loader.Stop();
        }
    }

    private void Loop(WebPage page)
    {
        long runTicks = Stopwatch.Frequency * RunMilliseconds / 1000;
        long paintTicks = Stopwatch.Frequency * PaintMilliseconds / 1000;
        while (!_stopping)
        {
            if (Environment.TickCount64 - Volatile.Read(ref _seen) > HiddenMilliseconds)
            {
                Thread.Sleep(HiddenSleepMilliseconds);
                continue;
            }

            bool handed = TakeHanded(page);
            bool ran = page.Run(runTicks);
            _changed |= handed || ran;
            if (page.Address.Length > 0)
            {
                _address = page.Address;
            }

            _title = page.Title;
            long now = Stopwatch.GetTimestamp();
            bool busy = page.Busy;
            if (_changed && (!busy || now - _lastPaint >= paintTicks))
            {
                Paint(page);
                _changed = false;
                _lastPaint = now;
                if (!_loaded && !busy)
                {
                    _loaded = true;
                    Post($"{page.Address}: loaded in {Milliseconds(now - _opened)} ms, {_loader.Requests} requests, {_loader.ReceivedBytes} bytes, '{page.Title}'");
                }
            }

            if (!handed && !ran)
            {
                // Nothing came and nothing was due: a timer may be, at the next look.
                Idle();
            }
        }
    }

    private void Idle()
    {
        lock (_gate)
        {
            if (_handed.Count == 0 && !_stopping)
            {
                Monitor.Wait(_gate, IdleMilliseconds);
            }
        }
    }

    /// <summary>Does what the shell handed the page since the last call.</summary>
    /// <returns>True when there was something.</returns>
    private bool TakeHanded(WebPage page)
    {
        lock (_gate)
        {
            if (_handed.Count == 0)
            {
                return false;
            }

            (_handed, _taken) = (_taken, _handed);
        }

        foreach (Action<WebPage> input in _taken)
        {
            input(page);
        }

        _taken.Clear();
        return true;
    }

    /// <summary>Paints the page into the picture of the thread, and leaves it in the slot for the shell.</summary>
    private void Paint(WebPage page)
    {
        _painting.Fit(page.Width, page.Height);
        page.Paint(_painting.Pixels);
        lock (_gate)
        {
            (_ready, _painting) = (_painting, _ready);
            _fresh = true;
        }
    }
}
