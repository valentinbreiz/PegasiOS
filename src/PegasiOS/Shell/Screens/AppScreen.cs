// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Aura.UI.Components;
using Aura.UI.Layout;
using Cosmos.Kernel.System.Diagnostics;
using PegasiOS.Apps;
using PegasiOS.Apps.Wasm;
using PegasiOS.Shell.Layout;
using PegasiOS.Wasm;
using PegasiOS.Wasm4;

namespace PegasiOS.Shell.Screens;

/// <summary>
/// An app of a package, on the screen: the system draws its layout, and its code, a
/// WebAssembly module, answers the layout's events and its own timers. The app is loaded when
/// its screen is first opened, runs while the screen is shown and waits where it was while
/// another one is. It is a process the Task Manager lists, and can end.
/// <para>
/// An app whose code stops (a trap, a call the system refused) keeps its last picture, with
/// the reason under it: the shell goes on. Opening it again starts it again.
/// </para>
/// </summary>
internal sealed class AppScreen : Screen
{
    /// <summary>How many characters of the font fit across the screen's content.</summary>
    private const int NoticeColumns = 42;

    /// <summary>The most lines the reason an app is not running takes on the screen. The log has all of it.</summary>
    private const int NoticeLines = 4;

    private readonly AppPackage _package;
    private readonly IWasmEngine _engine = WasmEngines.Create();

    private AppLayout? _layout;
    private WasmApp? _app;

    /// <summary>
    /// True once the screen tried to load its app, until the app is unloaded: a failed load is
    /// not tried again on every pass.
    /// </summary>
    private bool _loaded;

    /// <summary>The app asked for its own end while its code ran: it goes once that code returned.</summary>
    private bool _ending;

    private AppScreen(PhoneShell shell, AppPackage package) : base(shell, package.DisplayName)
    {
        _package = package;
    }

    /// <summary>
    /// The screen of the package embedded under a folder. Null, with the reason in the log,
    /// when its manifest cannot be read.
    /// </summary>
    public static AppScreen? Create(PhoneShell shell, string folder)
    {
        try
        {
            return new AppScreen(shell, AppPackage.Load(folder));
        }
        catch (Exception ex)
        {
            Log.WriteString("[PegasiOS] package ");
            Log.WriteString(folder);
            Log.WriteString(": ");
            Log.WriteString(ex.Message);
            Log.WriteString("\n");
            return null;
        }
    }

    /// <summary>An app that stopped, or could not be loaded, is tried again when its screen is opened again.</summary>
    public override void Shown()
    {
        if (_loaded && _app is null)
        {
            Unload();
        }
    }

    /// <summary>The controls take the finger, and their events run the app's code.</summary>
    public override void Update()
    {
        base.Update();
        Settle();
    }

    public override void Tick(DateTime now)
    {
        if (!_loaded)
        {
            _loaded = true;
            Load();
            return;
        }

        if (_app is not null)
        {
            _app.Tick(Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency);
            Settle();
        }
    }

    /// <summary>
    /// Does what the app's code asked for or caused while it ran, once it has returned: the
    /// app stopped, the app asked for its own end, or a control wants another size.
    /// </summary>
    private void Settle()
    {
        WasmApp? app = _app;
        AppLayout? layout = _layout;
        if (app is null || layout is null)
        {
            return;
        }

        if (app.Fault is not null)
        {
            Stop("Stopped: ", app.Fault);
        }
        else if (_ending)
        {
            Unload();
            Shell.Close(this);
        }
        else if (layout.ChangedSincePlaced())
        {
            Place(layout);
        }
    }

    private void Load()
    {
        AppLayout? layout = null;
        try
        {
            layout = AppLayout.Parse(_package.Layout, _package.ReadLayout(), ContentWidth, LoadCartridge);

            WasmModule module = _package.ReadModule();
            long start = Stopwatch.GetTimestamp();
            WasmApp app = new(_engine, module, layout, _package.Interfaces, Shell.Processes, Shell.Facts, WriteLine);
            long milliseconds = (Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;

            // The app is whole: its layout goes on the screen.
            AddTitle(layout.Title);
            foreach (Component control in layout.Controls)
            {
                AddChild(control);
            }

            foreach (LayoutNode node in layout.Nodes)
            {
                AddNode(node);
            }

            Place(layout);

            _layout = layout;
            _app = app;
            layout.Event = app.Raise;
            Process = Shell.Processes.Start(layout.Title, End, Show);
            Shell.Processes.Foreground = Process;

            Log.WriteString("[PegasiOS] app ");
            Log.WriteString(_package.Name);
            Log.WriteString(": ");
            Log.WriteNumber(module.Bytes.Length);
            Log.WriteString(" bytes, loaded by ");
            Log.WriteString(_engine.Name);
            Log.WriteString(" in ");
            Log.WriteNumber(milliseconds);
            Log.WriteString(" ms\n");

            start = Stopwatch.GetTimestamp();
            app.Start();
            milliseconds = (Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;
            if (app.Fault is null)
            {
                Log.WriteString("[PegasiOS] app ");
                Log.WriteString(_package.Name);
                Log.WriteString(": started in ");
                Log.WriteNumber(milliseconds);
                Log.WriteString(" ms\n");
            }
        }
        catch (Exception ex)
        {
            // A missing file, a wrong layout, a cartridge that was not loaded, an interface
            // the system does not have, a module that is not valid or imports what its package
            // was not granted. A layout that was built and never reached the screen is freed.
            if (_layout is null)
            {
                layout?.Dispose();
            }

            Stop("Not loaded: ", ex.Message);
        }
    }

    /// <summary>
    /// A WASM-4 console for a Wasm4 of the layout, with a cartridge of the package in it. The
    /// package asks for it as for anything beyond its own elements: with the "wasm4" interface.
    /// </summary>
    /// <exception cref="InvalidDataException">The package does not ask for the interface.</exception>
    /// <exception cref="FileNotFoundException">The package holds no file of that name.</exception>
    /// <exception cref="WasmException">The file is not a cartridge the console can run.</exception>
    private Wasm4Console LoadCartridge(string file)
    {
        if (!_package.Uses(Wasm4Interface.Name))
        {
            throw new InvalidDataException($"the package does not use the interface '{Wasm4Interface.Name}'.");
        }

        WasmModule cartridge = _package.ReadModule(file);
        long start = Stopwatch.GetTimestamp();
        Wasm4Console console = new(_engine, cartridge, WriteLine, Wasm4Interface.FrameBudget);
        long milliseconds = (Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;

        Log.WriteString("[PegasiOS] app ");
        Log.WriteString(_package.Name);
        Log.WriteString(": cartridge ");
        Log.WriteString(file);
        Log.WriteString(": ");
        Log.WriteNumber(cartridge.Bytes.Length);
        Log.WriteString(" bytes, loaded by ");
        Log.WriteString(_engine.Name);
        Log.WriteString(" in ");
        Log.WriteNumber(milliseconds);
        Log.WriteString(" ms\n");
        return console;
    }

    /// <summary>Another process, or the app itself, asked for the app's end.</summary>
    private void End()
    {
        if (_app is not null && _app.IsCalling)
        {
            // Its own code is running: the module cannot be dropped under it.
            _ending = true;
            return;
        }

        Unload();
        Shell.Close(this);
    }

    private void Show()
    {
        Shell.Open(this);
    }

    /// <summary>Ends the app for good, with the reason on the screen and in the log. Its last picture stays.</summary>
    private void Stop(string what, string reason)
    {
        _app = null;
        _ending = false;
        EndProcess();

        Log.WriteString("[PegasiOS] app ");
        Log.WriteString(_package.Name);
        Log.WriteString(": ");
        Log.WriteString(what);
        Log.WriteString(reason);
        Log.WriteString("\n");

        Add(new Label(Wrap(what + reason), Palette.DimText, 0, 0), Alignment.Start);
        Arrange();
    }

    /// <summary>Cuts a text into lines the screen is wide enough for, at spaces where it can.</summary>
    private static string Wrap(string text)
    {
        StringBuilder lines = new();
        int start = 0;
        for (int line = 0; line < NoticeLines && start < text.Length; line++)
        {
            int length = Math.Min(NoticeColumns, text.Length - start);
            if (start + length < text.Length)
            {
                // Back to the last space of the line, unless the line is one long word.
                int space = text.LastIndexOf(' ', start + length - 1, length);
                if (space > start)
                {
                    length = space - start;
                }
            }

            if (line > 0)
            {
                lines.Append('\n');
            }

            lines.Append(text, start, length);
            start += length;
            while (start < text.Length && text[start] == ' ')
            {
                start++;
            }
        }

        return lines.ToString();
    }

    /// <summary>Drops the app and its controls: the screen is as before it was first opened.</summary>
    private void Unload()
    {
        _app = null;
        _layout = null;
        _loaded = false;
        _ending = false;
        EndProcess();
        RemoveControls();
    }

    private void EndProcess()
    {
        if (Process is not null)
        {
            Shell.Processes.Remove(Process);
            Process = null;
        }
    }

    private void Place(AppLayout layout)
    {
        Arrange();
        layout.MarkPlaced();
    }

    private void WriteLine(string line)
    {
        Log.WriteString("[");
        Log.WriteString(_package.Name);
        Log.WriteString("] ");
        Log.WriteString(line);
        Log.WriteString("\n");
    }
}
