// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Aura.UI;
using Cosmos.Kernel.System.Diagnostics;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using PegasiOS.Apps.Interfaces;
using PegasiOS.Hardware;
using PegasiOS.Processes;
using PegasiOS.Shell.Components;
using PegasiOS.Shell.Screens;
using PegasiOS.Storage;

namespace PegasiOS.Shell;

/// <summary>
/// The phone's interface: the status bar, the screen shown and the navigation bar, each a root
/// component of the UI kit, and the history of screens Back walks. The kernel calls Update once
/// per pass and Draw when Update says the picture changed. The shell also keeps the phone's
/// processes, and counts for each app the time the screen shown takes.
/// </summary>
internal sealed class PhoneShell
{
    private const int TouchRadius = 22;
    private const int RingThickness = 3;
    private const int PressedRingThickness = 8;

    /// <summary>
    /// The folders under Resources/ of the phone's apps, in the order of their tiles. Every
    /// tile opens a package: the shell has no screen of its own but Home.
    /// </summary>
    private static readonly string[] s_packages = ["Apps/About", "Apps/CosmicInw4ders", "Apps/TaskManager", "Apps/Files"];

    private readonly Canvas _canvas;
    private readonly StatusBar _statusBar;
    private readonly NavigationBar _navigationBar;

    /// <summary>The screens opened, in order; the last one is shown. The home screen is always first.</summary>
    private readonly List<Screen> _history = [];

    private int _minute = -1;
    private int _pointerX = -1;
    private int _pointerY = -1;
    private bool _pressed;
    private bool _drawn;

    public int Width { get; }

    public int Height { get; }

    /// <summary>Where a screen starts, under the status bar.</summary>
    public int ContentTop => StatusBar.BarHeight;

    /// <summary>The height a screen has between the two bars.</summary>
    public int ContentHeight => Height - StatusBar.BarHeight - NavigationBar.BarHeight;

    /// <summary>The phone's processes: the shell, and each app whose code is loaded.</summary>
    public ProcessTable Processes { get; } = new();

    /// <summary>
    /// What the interfaces of the system work on, for the apps that ask for them: the
    /// processes, what the kernel found of the machine, the phone's storage.
    /// </summary>
    public PhoneServices Services { get; }

    private Screen Current => _history[_history.Count - 1];

    public PhoneShell(Canvas canvas, PhoneFacts facts, IFileStore storage)
    {
        _canvas = canvas;
        Width = canvas.Width;
        Height = canvas.Height;
        Services = new PhoneServices(Processes, facts, storage);

        _statusBar = new StatusBar(Width);
        _navigationBar = new NavigationBar(Height - NavigationBar.BarHeight, Width)
        {
            Back = Back,
            Home = GoHome
        };
        Gui.BottomInset = NavigationBar.BarHeight;

        // One whose manifest cannot be read gets no tile.
        List<Screen> apps = [];
        foreach (string package in s_packages)
        {
            AppScreen? app = AppScreen.Create(this, package);
            if (app is not null)
            {
                apps.Add(app);
            }
        }

        foreach (Screen app in apps)
        {
            app.Visible = false;
        }

        _history.Add(new HomeScreen(this, apps.ToArray()));
        _navigationBar.CanGoBack = false;

        KeyboardInput.Filter = OnKey;
    }

    /// <summary>Shows a screen over the current one. Back returns to the current one.</summary>
    public void Open(Screen screen)
    {
        Screen current = Current;
        if (ReferenceEquals(screen, current))
        {
            return;
        }

        current.Visible = false;

        // A screen is in the history once: opening it again brings it to the end.
        _history.Remove(screen);
        _history.Add(screen);
        Show(screen);
    }

    /// <summary>
    /// Back was pressed: the screen shown does what it has to do of it, and when it has
    /// nothing, the shell returns to the screen it was opened from. Nothing on the home screen.
    /// </summary>
    public void Back()
    {
        if (_history.Count > 1 && !Current.TakesBack())
        {
            Leave(Current);
        }
    }

    /// <summary>
    /// Returns from a screen to the one it was opened from, without asking it. Nothing when it
    /// is not the one shown, or is the home screen.
    /// </summary>
    public void Leave(Screen screen)
    {
        if (_history.Count <= 1 || !ReferenceEquals(screen, Current))
        {
            return;
        }

        Current.Visible = false;
        _history.RemoveAt(_history.Count - 1);
        Show(Current);
    }

    /// <summary>
    /// Takes a screen out of the history, for an app that ended: the shell leaves it when it
    /// is the one shown, else Back will not return to it.
    /// </summary>
    public void Close(Screen screen)
    {
        if (ReferenceEquals(screen, Current))
        {
            Leave(screen);
            return;
        }

        _history.Remove(screen);
        _navigationBar.CanGoBack = _history.Count > 1;
    }

    /// <summary>
    /// Ends a pass of the kernel's loop: what the pass took and the app shown was not charged
    /// is the shell's own time.
    /// </summary>
    /// <param name="busyTicks">How long the pass took in Stopwatch ticks, without the time the loop waited.</param>
    public void EndPass(long busyTicks)
    {
        Processes.EndPass(busyTicks);
    }

    /// <summary>Returns to the home screen, whatever was open.</summary>
    public void GoHome()
    {
        if (_history.Count <= 1)
        {
            return;
        }

        Current.Visible = false;
        _history.RemoveRange(1, _history.Count - 1);
        Show(Current);
    }

    /// <summary>
    /// Takes the pointer and the keys, lets the bars and the screen shown react, and moves the clock.
    /// </summary>
    /// <returns>True when the picture changed and Draw has to run.</returns>
    public bool Update(DateTime now)
    {
        PointerManager pointer = Gui.Pointer;
        pointer.Update();
        KeyboardInput.Update();

        // The app shown is the one that runs: what its screen takes in a pass, here and when
        // the frame is drawn, is its time.
        Screen shown = Current;
        Processes.Foreground = shown.Process;

        _statusBar.Update();
        long start = Stopwatch.GetTimestamp();
        shown.Update();
        Processes.ChargeForeground(Stopwatch.GetTimestamp() - start);
        _navigationBar.Update();

        // Keys no component of this screen read are dropped: no later frame would want them.
        while (KeyboardInput.TryGetKey(out _))
        {
        }

        if (now.Minute != _minute)
        {
            _minute = now.Minute;
            _statusBar.Time = Clock.Time(now);
        }

        // A tap on a bar may have opened another screen: this one's turn is over then.
        if (ReferenceEquals(shown, Current))
        {
            start = Stopwatch.GetTimestamp();
            shown.Tick(now);
            Processes.ChargeForeground(Stopwatch.GetTimestamp() - start);
        }

        // Not a short-circuit: each call marks its container.
        bool changed = !_drawn;
        changed |= _statusBar.RefreshDirty();
        changed |= Current.RefreshDirty();
        changed |= _navigationBar.RefreshDirty();

        if (pointer.X != _pointerX || pointer.Y != _pointerY || pointer.IsLeftButtonDown != _pressed)
        {
            _pointerX = pointer.X;
            _pointerY = pointer.Y;
            _pressed = pointer.IsLeftButtonDown;
            changed = true;
        }

        return changed;
    }

    /// <summary>Composes the bars and the screen, marks where the finger is and shows the frame.</summary>
    public void Draw()
    {
        // Drawing the screen shown is the work of the app it belongs to; putting the frame on
        // the panel is the shell's.
        long start = Stopwatch.GetTimestamp();
        Gui.Windows.DrawWindows();
        Processes.ChargeForeground(Stopwatch.GetTimestamp() - start);

        DrawTouch();
        _canvas.Display();
        _drawn = true;
    }

    private void Show(Screen screen)
    {
        // Shown after it is shown: showing a screen shows every component it holds, and the
        // screen then hides the ones that were hidden.
        screen.Visible = true;
        screen.Shown();
        screen.MarkDirty();
        _navigationBar.CanGoBack = _history.Count > 1;

        Log.WriteString("[PegasiOS] screen ");
        Log.WriteString(screen.Name);
        Log.WriteString("\n");
    }

    /// <summary>Escape is Back, for a keyboard on the dock. The other keys go to the components.</summary>
    private bool OnKey(KeyEvent key)
    {
        if (key.Key != Key.Escape)
        {
            return false;
        }

        Back();
        return true;
    }

    /// <summary>
    /// Marks the pointer, which stands in for the finger on a machine without a touchscreen:
    /// a ring, thicker while it presses. A ring and not a disc, so the component under the
    /// finger stays visible.
    /// </summary>
    private void DrawTouch()
    {
        int thickness = _pressed ? PressedRingThickness : RingThickness;
        for (int i = 0; i < thickness; i++)
        {
            _canvas.DrawCircle(Palette.Text, _pointerX, _pointerY, TouchRadius - i);
        }
    }
}
