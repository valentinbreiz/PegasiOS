// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>
/// An app whose code is a WebAssembly module, loaded. The module reaches nothing but what it
/// imports: the "app" interface, which this class gives every app (the elements of its own
/// layout, timers, the log), and the interfaces of the system its package was granted. It
/// draws nothing and never runs on its own: the kernel calls the functions it exports, "start"
/// once, then one for each event of the layout and each timer, and each returns.
/// <para>
/// A text crosses the border as an address in the module's memory and a length in bytes, in
/// UTF-8. An element crosses it as a number only this class resolves.
/// </para>
/// </summary>
internal sealed class WasmApp
{
    /// <summary>The module name an app imports the functions of its own interface from.</summary>
    public const string InterfaceName = "app";

    /// <summary>The memory the kernel gives an app, in pages of 64 KiB. It does not grow.</summary>
    public const int MemoryPages = 1;

    private const string MemoryName = "memory";
    private const string StartFunction = "start";
    private const char ItemSeparator = '\n';

    /// <summary>How many elements an app can hold at once: more than any layout has.</summary>
    private const int MaxElements = 256;

    private const int MaxTimers = 8;

    private readonly IAppView _view;
    private readonly Action<string> _log;
    private readonly IWasmInstance _instance;

    /// <summary>The elements the module found, in the order it found them: its number for one is its place here, from 1.</summary>
    private readonly List<AppElement> _elements = [];

    private readonly List<AppTimer> _timers = [];

    /// <summary>Whether the module exports a function, for each name an event asked for.</summary>
    private readonly Dictionary<string, bool> _handlers = [];

    /// <summary>Why the app stopped, null while it runs. A stopped app is not called again.</summary>
    public string? Fault { get; private set; }

    /// <summary>True while a function of the module runs: the app cannot be unloaded then.</summary>
    public bool IsCalling { get; private set; }

    /// <param name="engine">What runs the module.</param>
    /// <param name="module">The bytes of the app's .wasm file.</param>
    /// <param name="view">The app's layout.</param>
    /// <param name="interfaces">The interfaces of the system the app was granted.</param>
    /// <param name="log">Writes a line of the app to the kernel's log.</param>
    /// <exception cref="WasmException">
    /// The module is not valid, or imports a function no interface it was granted has.
    /// </exception>
    public WasmApp(IWasmEngine engine, byte[] module, IAppView view, IReadOnlyList<WasmImports> interfaces, Action<string> log)
    {
        _view = view;
        _log = log;

        WasmImports[] imports = new WasmImports[interfaces.Count + 1];
        imports[0] = CreateInterface();
        for (int i = 0; i < interfaces.Count; i++)
        {
            imports[i + 1] = interfaces[i];
        }

        _instance = engine.Instantiate(module, imports);
    }

    /// <summary>Runs the app's "start" function, if it has one: it fills the screen and asks for its timers.</summary>
    public void Start()
    {
        if (_instance.Exports(StartFunction))
        {
            Call(StartFunction);
        }
    }

    /// <summary>
    /// Runs the function an event of the layout names (onClick="endTask"). An event no function
    /// answers is written to the log, and the app goes on.
    /// </summary>
    public void Raise(string handler)
    {
        if (Fault is not null)
        {
            return;
        }

        if (!_handlers.TryGetValue(handler, out bool exported))
        {
            exported = _instance.Exports(handler);
            _handlers[handler] = exported;
        }

        if (!exported)
        {
            _log($"the event '{handler}' has no function");
            return;
        }

        Call(handler);
    }

    /// <summary>
    /// Runs the timers that are due. The kernel calls it on each pass while the app is on the
    /// screen: a timer that came due several times while the app waited runs once.
    /// </summary>
    /// <param name="milliseconds">The time now, on a clock that only grows.</param>
    public void Tick(long milliseconds)
    {
        // By index: a timer's function may ask for another timer.
        for (int i = 0; i < _timers.Count && Fault is null; i++)
        {
            AppTimer timer = _timers[i];
            if (timer.Due < 0)
            {
                timer.Due = milliseconds + timer.Interval;
            }
            else if (milliseconds >= timer.Due)
            {
                timer.Due = milliseconds + timer.Interval;
                Call(timer.Handler);
            }
        }
    }

    private void Call(string function)
    {
        if (Fault is not null)
        {
            return;
        }

        IsCalling = true;
        try
        {
            _instance.Call(function);
        }
        catch (WasmException ex)
        {
            // A trap, or a call one of the host's functions refused: the message says which.
            Fault = ex.Message;
        }
        finally
        {
            IsCalling = false;
        }
    }

    /// <summary>The interface every app has: its memory and the functions over its own screen.</summary>
    private WasmImports CreateInterface()
    {
        WasmImports imports = new(InterfaceName);
        imports.SetMemory(MemoryName, MemoryPages);

        imports.AddFunction("find", 2, Find);
        imports.AddAction("set_text", 3, SetText);
        imports.AddAction("set_items", 3, SetItems);
        imports.AddFunction("selected_index", 1, GetSelectedIndex);
        imports.AddAction("select", 2, Select);
        imports.AddAction("every", 3, Every);
        imports.AddAction("log", 2, Log);
        return imports;
    }

    /// <summary>find(id, length): the number of the element with that id. An id the layout does not have stops the app.</summary>
    private int Find(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        string id = WasmText.Read(memory, arguments[0], arguments[1], "app.find");
        AppElement element = _view.Find(id) ?? throw new WasmException($"app.find: the layout has no element with the id '{id}'.");

        // Found again, an element keeps its number.
        for (int i = 0; i < _elements.Count; i++)
        {
            if (ReferenceEquals(_elements[i], element))
            {
                return i + 1;
            }
        }

        if (_elements.Count >= MaxElements)
        {
            throw new WasmException($"app.find: an app holds {MaxElements} elements at most.");
        }

        _elements.Add(element);
        return _elements.Count;
    }

    /// <summary>set_text(element, text, length).</summary>
    private int SetText(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set_text");
        string text = WasmText.Read(memory, arguments[1], arguments[2], "app.set_text");
        try
        {
            element.SetText(text);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set_text: {ex.Message}");
        }

        return 0;
    }

    /// <summary>set_items(element, text, length): the rows of a list, one on each line of the text.</summary>
    private int SetItems(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set_items");
        string text = WasmText.Read(memory, arguments[1], arguments[2], "app.set_items");
        string[] items = text.Length == 0 ? [] : text.Split(ItemSeparator);
        try
        {
            element.SetItems(items);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set_items: {ex.Message}");
        }

        return 0;
    }

    /// <summary>selected_index(element): the row selected in a list, from 0, or -1.</summary>
    private int GetSelectedIndex(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.selected_index");
        try
        {
            return element.SelectedIndex;
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.selected_index: {ex.Message}");
        }
    }

    /// <summary>select(element, index): selects a row of a list, or none with -1.</summary>
    private int Select(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.select");
        try
        {
            element.SelectedIndex = arguments[1];
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.select: {ex.Message}");
        }

        return 0;
    }

    /// <summary>
    /// every(milliseconds, name, length): calls the function the module exports under that
    /// name on that period, the first time one period from now.
    /// </summary>
    private int Every(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        int interval = arguments[0];
        string handler = WasmText.Read(memory, arguments[1], arguments[2], "app.every");
        if (interval <= 0)
        {
            throw new WasmException($"app.every: a period of {interval} ms.");
        }

        if (_timers.Count >= MaxTimers)
        {
            throw new WasmException($"app.every: an app has {MaxTimers} timers at most.");
        }

        if (!_instance.Exports(handler))
        {
            throw new WasmException($"app.every: the module exports no function named '{handler}'.");
        }

        _timers.Add(new AppTimer(handler, interval));
        return 0;
    }

    /// <summary>log(text, length): a line in the kernel's log, after the app's name.</summary>
    private int Log(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        _log(WasmText.Read(memory, arguments[0], arguments[1], "app.log"));
        return 0;
    }

    private AppElement Element(int number, string function)
    {
        if (number < 1 || number > _elements.Count)
        {
            throw new WasmException($"{function}: {number} is not an element the app found.");
        }

        return _elements[number - 1];
    }
}
