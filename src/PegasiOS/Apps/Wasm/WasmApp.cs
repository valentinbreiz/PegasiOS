// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>
/// An app whose code is a WebAssembly module, loaded. The module reaches nothing but what it
/// imports: the "app" interface, which this class gives every app (the elements of its own
/// layout, its events, its timers, the log), and the interfaces of the system its package was
/// granted. It draws nothing and never runs on its own: the kernel calls it, once to start,
/// then for each event of the layout and each timer the app asked for, and each call returns.
/// <para>
/// The module carries its own runtime and its own memory, which the kernel holds to
/// <see cref="MaxMemoryPages"/>, and each call into it to <see cref="CallBudget"/>: an app
/// that takes too much of either stops, and the phone goes on.
/// </para>
/// <para>
/// What crosses the border is laid out as <see cref="AppAbi"/> says. An element crosses it as
/// a number only this class resolves, and an action of the app as a number of the app's own.
/// </para>
/// </summary>
internal sealed class WasmApp
{
    /// <summary>The interface every app has.</summary>
    public const string InterfaceName = "app";

    /// <summary>The most memory an app may have, in pages of 64 KiB: 4 MiB.</summary>
    public const int MaxMemoryPages = 64;

    /// <summary>
    /// The most instructions one call into an app may run. The Task Manager's longest, a
    /// refresh in which its collector runs, is a tenth of it.
    /// </summary>
    public const long CallBudget = 20_000_000;

    /// <summary>How many elements an app can hold at once: more than any layout has.</summary>
    private const int MaxElements = 256;

    private const int MaxEvents = 64;
    private const int MaxTimers = 8;

    private static readonly WasmLoadOptions s_options = new()
    {
        OwnMemory = AppAbi.Memory,
        MaxMemoryPages = MaxMemoryPages,
        CallsBack = true,
        CallBudget = CallBudget
    };

    private readonly IAppView _view;
    private readonly Action<string> _log;
    private readonly IWasmInstance _instance;

    /// <summary>Writes what a function of the "app" interface returns into the app's memory.</summary>
    private readonly AppWriter _writer = new();

    /// <summary>The elements the module found, in the order it found them: its number for one is its place here, from 1.</summary>
    private readonly List<AppElement> _elements = [];

    /// <summary>The action the app asked for, for each event of the layout it named.</summary>
    private readonly Dictionary<string, int> _actions = [];

    private readonly List<AppTimer> _timers = [];

    /// <summary>Whether the module exports a post-return function, for each function called.</summary>
    private readonly Dictionary<string, bool> _postReturns = [];

    /// <summary>Why the app stopped, null while it runs. A stopped app is not called again.</summary>
    public string? Fault { get; private set; }

    /// <summary>True while a function of the module runs: the app cannot be unloaded then.</summary>
    public bool IsCalling { get; private set; }

    /// <param name="engine">What runs the module.</param>
    /// <param name="module">The app's .wasm file.</param>
    /// <param name="view">The app's layout.</param>
    /// <param name="interfaces">The names of the interfaces of the system the app was granted.</param>
    /// <param name="services">What of the phone the interfaces of the system work on.</param>
    /// <param name="log">Writes a line of the app to the kernel's log.</param>
    /// <exception cref="WasmException">
    /// The module is not valid, imports a function no interface it was granted has, starts with
    /// more memory than an app may have, or its runtime failed to set itself up.
    /// </exception>
    /// <exception cref="System.IO.InvalidDataException">The system has no interface of one of those names.</exception>
    /// <remarks>
    /// The phone's parts come in one object, so that every argument is in a register. With
    /// <c>this</c>, a ninth argument goes on the stack, and on ARM64 Cosmos returns to address
    /// 0 from a method that makes such a call and catches an exception, as the screen that
    /// loads an app does. docs/app-architecture.md, "On Cosmos 3.0.97", has what was measured.
    /// </remarks>
    public WasmApp(IWasmEngine engine, WasmModule module, IAppView view, IReadOnlyList<string> interfaces, PhoneServices services, Action<string> log)
    {
        _view = view;
        _log = log;

        WasmImports[] imports = new WasmImports[interfaces.Count + 1];
        imports[0] = CreateInterface();
        for (int i = 0; i < interfaces.Count; i++)
        {
            imports[i + 1] = AppInterfaces.Create(interfaces[i], services, _writer, Element);
        }

        _instance = engine.Instantiate(module, s_options, imports);
        _writer.Bind(_instance);
        _instance.Call(AppAbi.Initialize);
    }

    /// <summary>Runs the app's start: it fills the screen and asks for its events and its timers.</summary>
    public void Start()
    {
        Call(AppAbi.Start);
    }

    /// <summary>
    /// Runs the action the app asked for an event of the layout (onClick="endTask"). An event
    /// the app asked nothing for is written to the log, and the app goes on.
    /// </summary>
    public void Raise(string name)
    {
        if (Fault is not null)
        {
            return;
        }

        if (!_actions.TryGetValue(name, out int action))
        {
            _log($"the event '{name}' has no action");
            return;
        }

        Call(AppAbi.Run, action);
    }

    /// <summary>Whether the app asked for an action when the layout raises that event.</summary>
    public bool HasAction(string name)
    {
        return Fault is null && _actions.ContainsKey(name);
    }

    /// <summary>
    /// Runs the timers that are due. The kernel calls it on each pass while the app is on the
    /// screen: a timer that came due several times while the app waited runs once.
    /// </summary>
    /// <param name="milliseconds">The time now, on a clock that only grows.</param>
    public void Tick(long milliseconds)
    {
        // By index: a timer's action may ask for another timer.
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
                Call(AppAbi.Run, timer.Action);
            }
        }
    }

    private void Call(string function, params ReadOnlySpan<int> arguments)
    {
        if (Fault is not null)
        {
            return;
        }

        IsCalling = true;
        try
        {
            _instance.Call(function, arguments);
            if (HasPostReturn(function))
            {
                _instance.Call(function + AppAbi.PostReturnSuffix);
            }
        }
        catch (WasmException ex)
        {
            // A trap, an exception the app did not catch, a call past its budget, or a call
            // one of the host's functions refused: the message says which, after the name of
            // the world's function that was running ("run: app.set-text: ...").
            Fault = ex.Message.StartsWith(AppAbi.ExportPrefix, StringComparison.Ordinal) ? ex.Message[AppAbi.ExportPrefix.Length..] : ex.Message;
        }
        finally
        {
            IsCalling = false;
        }
    }

    private bool HasPostReturn(string function)
    {
        if (!_postReturns.TryGetValue(function, out bool exported))
        {
            exported = _instance.Exports(function + AppAbi.PostReturnSuffix);
            _postReturns[function] = exported;
        }

        return exported;
    }

    /// <summary>The interface every app has: the functions over its own screen.</summary>
    private WasmImports CreateInterface()
    {
        WasmImports imports = new(AppAbi.Interface(InterfaceName));
        imports.AddFunction("find", 2, Find);
        imports.AddAction("set-text", 3, SetText);
        imports.AddAction("text", 2, GetText);
        imports.AddAction("set-items", 3, SetItems);
        imports.AddAction("set-rows", 3, SetRows);
        imports.AddAction("add-rows", 3, AddRows);
        imports.AddAction("show-row", 2, ShowRow);
        imports.AddAction("set-marking", 2, SetMarking);
        imports.AddAction("set-mark", 3, SetMark);
        imports.AddAction("marks", 2, GetMarks);
        imports.AddAction("show", 1, Show);
        imports.AddAction("hide", 1, Hide);
        imports.AddAction("set-enabled", 2, SetEnabled);
        imports.AddAction("leave", 0, Leave);
        imports.AddFunction("selected-index", 1, GetSelectedIndex);
        imports.AddAction("select", 2, Select);
        imports.AddFunction("checked", 1, GetChecked);
        imports.AddAction("set-checked", 2, SetChecked);
        imports.AddFunction("value", 1, GetValue);
        imports.AddAction("set-value", 2, SetValue);
        imports.AddAction("on", 3, On);
        imports.AddAction("every", 2, Every);
        imports.AddAction("log", 2, Log);
        imports.AddFunction("buttons", 1, GetButtons);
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

    /// <summary>set-text(element, text, length).</summary>
    private int SetText(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-text");
        string text = WasmText.Read(memory, arguments[1], arguments[2], "app.set-text");
        try
        {
            element.SetText(text);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-text: {ex.Message}");
        }

        return 0;
    }

    /// <summary>text(element, result): what the element says or holds. The text's address and its length are written at "result".</summary>
    private int GetText(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.text");
        string text;
        try
        {
            text = element.GetText();
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.text: {ex.Message}");
        }

        _writer.WriteText(arguments[1], text, "app.text");
        return 0;
    }

    /// <summary>set-items(element, items, count): the rows of a list.</summary>
    private int SetItems(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-items");
        string[] items = WasmText.ReadList(memory, arguments[1], arguments[2], "app.set-items");
        try
        {
            element.SetItems(items);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-items: {ex.Message}");
        }

        return 0;
    }

    /// <summary>set-rows(element, rows, count): the rows of a list, each a picture and three texts: its title, its note, its detail.</summary>
    private int SetRows(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-rows");
        ListItem[] rows = ReadRows(memory, arguments[1], arguments[2], "app.set-rows");
        try
        {
            element.SetRows(rows);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-rows: {ex.Message}");
        }

        return 0;
    }

    /// <summary>add-rows(element, rows, count): rows after the ones a list has.</summary>
    private int AddRows(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.add-rows");
        ListItem[] rows = ReadRows(memory, arguments[1], arguments[2], "app.add-rows");
        try
        {
            element.AddRows(rows);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.add-rows: {ex.Message}");
        }

        return 0;
    }

    /// <summary>Reads a list of rows the app passes.</summary>
    /// <exception cref="WasmException">The list or one of its texts is not inside the app's memory, is too long, or a row has a picture the system does not have.</exception>
    private static ListItem[] ReadRows(ReadOnlySpan<byte> memory, int address, int count, string function)
    {
        if (count < 0 || count > WasmText.MaxItems)
        {
            throw new WasmException($"{function}: a list of {count} rows, and the system reads {WasmText.MaxItems} at most.");
        }

        if (address < 0 || (long)address + ((long)count * AppAbi.ListRowSize) > memory.Length)
        {
            throw new WasmException($"{function}: a list of {count} rows at {address} is outside the app's memory.");
        }

        ListItem[] rows = new ListItem[count];
        for (int i = 0; i < count; i++)
        {
            int row = address + (i * AppAbi.ListRowSize);
            int icon = memory[row + AppAbi.ListRowIconOffset];
            if (icon >= AppAbi.RowIcons)
            {
                throw new WasmException($"{function}: a row has the picture {icon}, and the system has {AppAbi.RowIcons}.");
            }

            string[] texts = WasmText.ReadList(memory, row + AppAbi.ListRowTextsOffset, AppAbi.ListRowTexts, function);
            rows[i] = new ListItem((RowIcon)icon, texts[0], texts[1], texts[2]);
        }

        return rows;
    }

    /// <summary>show-row(element, index): scrolls a list no further than it takes to show a row whole.</summary>
    private int ShowRow(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.show-row");
        try
        {
            element.ShowRow(arguments[1]);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.show-row: {ex.Message}");
        }

        return 0;
    }

    /// <summary>set-marking(element, marking): starts the marking of a list, or stops it with 0.</summary>
    private int SetMarking(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-marking");
        try
        {
            element.SetMarking(arguments[1] != 0);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-marking: {ex.Message}");
        }

        return 0;
    }

    /// <summary>set-mark(element, index, marked): marks a row of a list, or clears its mark with 0. An index of -1 is every row.</summary>
    private int SetMark(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-mark");
        try
        {
            element.SetMark(arguments[1], arguments[2] != 0);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-mark: {ex.Message}");
        }

        return 0;
    }

    /// <summary>marks(element, result): the rows of a list that are marked. The list's address and its count are written at "result".</summary>
    private int GetMarks(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.marks");
        IReadOnlyList<int> marks;
        try
        {
            marks = element.GetMarks();
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.marks: {ex.Message}");
        }

        _writer.Require(arguments[1], 2 * sizeof(int), "app.marks");
        int list = _writer.Allocate(sizeof(int), marks.Count * sizeof(int), "app.marks");
        for (int i = 0; i < marks.Count; i++)
        {
            _writer.WriteInt32(list + (i * sizeof(int)), marks[i], "app.marks");
        }

        _writer.WriteList(arguments[1], list, marks.Count, "app.marks");
        return 0;
    }

    /// <summary>show(element): shows a command bar, or opens a dialog.</summary>
    private int Show(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        SetShown(arguments[0], true, "app.show");
        return 0;
    }

    /// <summary>hide(element): hides a command bar, or closes a dialog.</summary>
    private int Hide(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        SetShown(arguments[0], false, "app.hide");
        return 0;
    }

    private void SetShown(int number, bool shown, string function)
    {
        AppElement element = Element(number, function);
        try
        {
            element.SetShown(shown);
        }
        catch (AppException ex)
        {
            throw new WasmException($"{function}: {ex.Message}");
        }
    }

    /// <summary>set-enabled(element, enabled): whether a command can be tapped.</summary>
    private int SetEnabled(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-enabled");
        try
        {
            element.SetEnabled(arguments[1] != 0);
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-enabled: {ex.Message}");
        }

        return 0;
    }

    /// <summary>leave(): leaves the app's screen for the one it was opened from, once the app's code has returned.</summary>
    private int Leave(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        _view.Leave();
        return 0;
    }

    /// <summary>selected-index(element): the row selected in a list, from 0, or -1.</summary>
    private int GetSelectedIndex(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.selected-index");
        try
        {
            return element.SelectedIndex;
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.selected-index: {ex.Message}");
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

    /// <summary>checked(element): 1 when a switch is on, 0 when it is off.</summary>
    private int GetChecked(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.checked");
        try
        {
            return element.IsChecked ? 1 : 0;
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.checked: {ex.Message}");
        }
    }

    /// <summary>set-checked(element, state): turns a switch on, or off with 0.</summary>
    private int SetChecked(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-checked");
        try
        {
            element.IsChecked = arguments[1] != 0;
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-checked: {ex.Message}");
        }

        return 0;
    }

    /// <summary>value(element): where the knob of a slider is.</summary>
    private int GetValue(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.value");
        try
        {
            return element.Value;
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.value: {ex.Message}");
        }
    }

    /// <summary>set-value(element, value): moves the knob of a slider.</summary>
    private int SetValue(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.set-value");
        try
        {
            element.Value = arguments[1];
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.set-value: {ex.Message}");
        }

        return 0;
    }

    /// <summary>on(event, length, action): runs that action of the app each time the layout raises that event.</summary>
    private int On(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        string name = WasmText.Read(memory, arguments[0], arguments[1], "app.on");
        if (!_actions.ContainsKey(name) && _actions.Count >= MaxEvents)
        {
            throw new WasmException($"app.on: an app answers {MaxEvents} events at most.");
        }

        _actions[name] = arguments[2];
        return 0;
    }

    /// <summary>every(milliseconds, action): runs that action of the app on that period, the first time one period from now.</summary>
    private int Every(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        int interval = arguments[0];
        if (interval <= 0)
        {
            throw new WasmException($"app.every: a period of {interval} ms.");
        }

        if (_timers.Count >= MaxTimers)
        {
            throw new WasmException($"app.every: an app has {MaxTimers} timers at most.");
        }

        _timers.Add(new AppTimer(arguments[1], interval));
        return 0;
    }

    /// <summary>log(text, length): a line in the kernel's log, after the app's name.</summary>
    private int Log(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        _log(WasmText.Read(memory, arguments[0], arguments[1], "app.log"));
        return 0;
    }

    /// <summary>buttons(element): the buttons of a GamePad that are held now, as the bits of the flags.</summary>
    private int GetButtons(Span<byte> memory, ReadOnlySpan<int> arguments)
    {
        AppElement element = Element(arguments[0], "app.buttons");
        try
        {
            return (int)element.HeldButtons;
        }
        catch (AppException ex)
        {
            throw new WasmException($"app.buttons: {ex.Message}");
        }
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
