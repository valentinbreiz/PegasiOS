// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics;
using System.Numerics;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Layout;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Input;
using PegasiOS.Shell.Controls;
using PegasiOS.Wasm;
using PegasiOS.Wasm4;

namespace PegasiOS.Shell.Screens;

/// <summary>
/// A WASM-4 cartridge, played: the console's screen, a gamepad under it for a finger, and the
/// same buttons on a keyboard (the arrows, X or the space bar, Z or C). The cartridge is a
/// WebAssembly module: the first app of the phone that is not compiled into the kernel's own
/// code. It is loaded when the screen is first opened and runs while the screen is shown. Once
/// loaded it is a process, which the Task Manager lists and can end: the cartridge is then
/// loaded again the next time the screen is opened.
/// </summary>
internal sealed class GameScreen : Screen
{
    /// <summary>How many pixels of the panel a pixel of the console takes, each way.</summary>
    private const int ViewScale = 4;

    private const int DirectionSize = 96;
    private const int ActionSize = 128;
    private const int ActionGap = 24;
    private const int PadHeight = DirectionSize * 3;

    /// <summary>
    /// How many frames a key pressed holds its button. The kernel's keyboard reports a key
    /// going down and not its release, so a press counts for a moment, which a key held
    /// renews each time it repeats.
    /// </summary>
    private const int KeyHoldFrames = 8;

    /// <summary>
    /// The most frames run in one pass of the shell. A pass that took longer than that many
    /// frames drops the rest: the game slows down instead of running further and further behind.
    /// </summary>
    private const int MaxFramesPerPass = 3;

    /// <summary>How many characters of the font fit across the screen's content.</summary>
    private const int StatusColumns = 42;

    /// <summary>How often the frame rate is written to the log, in seconds.</summary>
    private const int LogPeriodSeconds = 10;

    /// <summary>The line under the game before a cartridge is loaded.</summary>
    private const string IdleStatus = "WASM-4";

    private static readonly (Key Key, Wasm4Buttons Button)[] s_keys =
    [
        (Key.LeftArrow, Wasm4Buttons.Left),
        (Key.RightArrow, Wasm4Buttons.Right),
        (Key.UpArrow, Wasm4Buttons.Up),
        (Key.DownArrow, Wasm4Buttons.Down),
        (Key.X, Wasm4Buttons.X),
        (Key.Spacebar, Wasm4Buttons.X),
        (Key.Z, Wasm4Buttons.Z),
        (Key.C, Wasm4Buttons.Z)
    ];

    private readonly string _cartridge;
    private readonly IWasmEngine _engine = WasmEngines.Create();
    private readonly GameView _view;
    private readonly Label _status;
    private readonly PadButton _left;
    private readonly PadButton _right;
    private readonly PadButton _up;
    private readonly PadButton _down;
    private readonly PadButton _x;
    private readonly PadButton _z;

    /// <summary>For each bit of a gamepad's byte, how many more frames a key holds that button.</summary>
    private readonly int[] _keyFrames = new int[8];

    private Wasm4Console? _console;
    private bool _loadAnnounced;
    private bool _stopped;

    /// <summary>When the count of frames started, and how many ran since: the next one is due when the clock says so.</summary>
    private long _origin;
    private long _framesRun;

    private long _secondStart;
    private int _framesThisSecond;
    private int _secondsUntilLog;

    /// <param name="shell">The shell the screen is part of.</param>
    /// <param name="name">The screen's short name, for its tile and the log.</param>
    /// <param name="title">The cartridge's title, at the top of the screen.</param>
    /// <param name="cartridge">The cartridge's file under Resources/.</param>
    /// <param name="credit">Who made the cartridge, shown under the gamepad.</param>
    public GameScreen(PhoneShell shell, string name, string title, string cartridge, string credit) : base(shell, name)
    {
        _cartridge = cartridge;

        AddTitle(title);

        _view = new GameView(0, 0, ViewScale);
        Add(_view, Alignment.Center);

        _status = new Label(IdleStatus, Palette.DimText, 0, 0);
        Add(_status, Alignment.Center);

        // The directions in a cross on the left, the two action buttons on the right, X the
        // outer and lower one, as on the console's own picture of its gamepad.
        Container pad = new(0, 0, ContentWidth, PadHeight);
        _up = new PadButton("^", DirectionSize, 0, DirectionSize, DirectionSize);
        _left = new PadButton("<", 0, DirectionSize, DirectionSize, DirectionSize);
        _right = new PadButton(">", DirectionSize * 2, DirectionSize, DirectionSize, DirectionSize);
        _down = new PadButton("v", DirectionSize, DirectionSize * 2, DirectionSize, DirectionSize);
        _x = new PadButton("X", ContentWidth - ActionSize, PadHeight - ActionSize - ActionGap, ActionSize, ActionSize);
        _z = new PadButton("Z", ContentWidth - (ActionSize * 2) - ActionGap, PadHeight - ActionSize, ActionSize, ActionSize);
        PadButton[] buttons = [_up, _left, _right, _down, _x, _z];
        foreach (PadButton button in buttons)
        {
            pad.AddChild(button);
        }

        Add(pad);
        Add(new Label(credit, Palette.DimText, 0, 0), Alignment.Center);
        Arrange();
    }

    /// <summary>
    /// Takes the keys of the gamepad from the keyboard. Escape never gets here: the shell's
    /// filter takes it first, for Back. Any other key is dropped, as the shell drops what a
    /// screen did not read.
    /// </summary>
    public override void Update()
    {
        base.Update();

        while (KeyboardInput.TryGetKey(out KeyEvent key))
        {
            foreach ((Key Key, Wasm4Buttons Button) mapping in s_keys)
            {
                if (key.Key == mapping.Key)
                {
                    _keyFrames[BitOperations.TrailingZeroCount((int)mapping.Button)] = KeyHoldFrames;
                }
            }
        }
    }

    public override void Tick(DateTime now)
    {
        if (_stopped)
        {
            return;
        }

        if (_console is null)
        {
            // Loading takes about a second, during which nothing is drawn: the screen is
            // shown first, saying so, and the cartridge is loaded at the next pass.
            if (!_loadAnnounced)
            {
                _loadAnnounced = true;
                SetStatus("Loading...");
                return;
            }

            Load();
            return;
        }

        long ticks = Stopwatch.GetTimestamp();
        long due = ((ticks - _origin) * Wasm4Console.FramesPerSecond / Stopwatch.Frequency) - _framesRun;
        if (due <= 0)
        {
            return;
        }

        if (due > MaxFramesPerPass)
        {
            // Too far behind to catch up, or the screen was away: the count starts again from now.
            due = MaxFramesPerPass;
            _origin = ticks;
            _framesRun = -due;
        }

        PointerManager pointer = Gui.Pointer;
        bool pressed = pointer.IsLeftButtonDown && _view.IsInside(pointer.X, pointer.Y);
        _console.SetPointer(_view.ColumnAt(pointer.X), _view.RowAt(pointer.Y), pressed);

        for (long frame = 0; frame < due; frame++)
        {
            _console.SetGamepad(0, ReadButtons());
            _console.RunFrame();
        }

        _framesRun += due;
        _framesThisSecond += (int)due;
        _view.Show(_console);

        if (_console.Fault is not null)
        {
            Stop("Stopped: ", _console.Fault);
            return;
        }

        CountSecond(ticks);
    }

    /// <summary>The buttons held now: those under the finger, and those a key holds for some frames more.</summary>
    private Wasm4Buttons ReadButtons()
    {
        Wasm4Buttons buttons = Wasm4Buttons.None;
        buttons |= _left.Held ? Wasm4Buttons.Left : Wasm4Buttons.None;
        buttons |= _right.Held ? Wasm4Buttons.Right : Wasm4Buttons.None;
        buttons |= _up.Held ? Wasm4Buttons.Up : Wasm4Buttons.None;
        buttons |= _down.Held ? Wasm4Buttons.Down : Wasm4Buttons.None;
        buttons |= _x.Held ? Wasm4Buttons.X : Wasm4Buttons.None;
        buttons |= _z.Held ? Wasm4Buttons.Z : Wasm4Buttons.None;

        for (int bit = 0; bit < _keyFrames.Length; bit++)
        {
            if (_keyFrames[bit] > 0)
            {
                _keyFrames[bit]--;
                buttons |= (Wasm4Buttons)(1 << bit);
            }
        }

        return buttons;
    }

    private void Load()
    {
        try
        {
            WasmModule cartridge = EmbeddedFiles.ReadModule(_cartridge);

            long start = Stopwatch.GetTimestamp();
            _console = new Wasm4Console(_engine, cartridge, LogTrace);
            long milliseconds = (Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;

            Log.WriteString("[PegasiOS] cartridge ");
            Log.WriteString(_cartridge);
            Log.WriteString(": ");
            Log.WriteNumber(cartridge.Bytes.Length);
            Log.WriteString(" bytes, loaded by ");
            Log.WriteString(_engine.Name);
            Log.WriteString(" in ");
            Log.WriteNumber(milliseconds);
            Log.WriteString(" ms\n");

            _origin = Stopwatch.GetTimestamp();
            _framesRun = 0;
            _framesThisSecond = 0;
            _secondStart = _origin;
            _secondsUntilLog = 1;
            SetStatus($"WASM-4 on {_engine.Name}");

            Process = Shell.Processes.Start(Name, Unload, Show);
            Shell.Processes.Foreground = Process;
        }
        catch (Exception ex)
        {
            // A missing file, a module that is not valid, or one the console cannot run.
            Stop("Not loaded: ", ex.Message);
        }
    }

    /// <summary>Once a second, shows how many frames ran in it; every few seconds, logs it.</summary>
    private void CountSecond(long ticks)
    {
        long elapsed = ticks - _secondStart;
        if (elapsed < Stopwatch.Frequency)
        {
            return;
        }

        long framesPerSecond = _framesThisSecond * Stopwatch.Frequency / elapsed;
        _secondStart = ticks;
        _framesThisSecond = 0;
        SetStatus($"WASM-4 on {_engine.Name}, {framesPerSecond} fps");

        _secondsUntilLog--;
        if (_secondsUntilLog <= 0)
        {
            _secondsUntilLog = LogPeriodSeconds;
            Log.WriteString("[PegasiOS] game ");
            Log.WriteNumber(framesPerSecond);
            Log.WriteString(" fps\n");
        }
    }

    /// <summary>
    /// Ends the game because another process asked: the cartridge is dropped, and the screen is
    /// as before it was first opened.
    /// </summary>
    private void Unload()
    {
        _console = null;
        _loadAnnounced = false;
        Array.Clear(_keyFrames);
        EndProcess();

        _view.Blank();
        SetStatus(IdleStatus);
        Shell.Close(this);

        Log.WriteString("[PegasiOS] cartridge ");
        Log.WriteString(_cartridge);
        Log.WriteString(": ended\n");
    }

    private void Show()
    {
        Shell.Open(this);
    }

    private void EndProcess()
    {
        if (Process is not null)
        {
            Shell.Processes.Remove(Process);
            Process = null;
        }
    }

    /// <summary>Ends the game for good, with the reason on the screen and in the log.</summary>
    private void Stop(string what, string reason)
    {
        _stopped = true;
        EndProcess();

        Log.WriteString("[PegasiOS] cartridge ");
        Log.WriteString(_cartridge);
        Log.WriteString(": ");
        Log.WriteString(what);
        Log.WriteString(reason);
        Log.WriteString("\n");

        string text = what + reason;
        SetStatus(text.Length > StatusColumns ? text.Substring(0, StatusColumns) : text);
    }

    /// <summary>Changes the line under the game, and centers it again: another text is another width.</summary>
    private void SetStatus(string text)
    {
        if (text == _status.Text)
        {
            return;
        }

        _status.Text = text;
        Arrange();
    }

    private static void LogTrace(string line)
    {
        Log.WriteString("[cartridge] ");
        Log.WriteString(line);
        Log.WriteString("\n");
    }
}
