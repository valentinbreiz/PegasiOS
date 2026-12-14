// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.IO;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Parser;
using Aura.UI.Touch;
using PegasiOS.Apps;
using PegasiOS.Network;
using PegasiOS.Wasm;
using PegasiOS.Wasm4;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// The screen of an app, built from its layout file: the phone's components, placed by the
/// UI kit's layout, and the elements the app's code finds by id. The file is in the format of
/// Aura's layout files, with a Screen where Aura has a Window and the phone's own components.
/// The app's code draws nothing: it changes what the elements show, and the layout's events
/// call it by the names the file gives them.
/// </summary>
internal sealed class AppLayout : IAppView
{
    private readonly Dictionary<string, AppElement> _elements = [];
    private readonly List<ControlNode> _controlNodes = [];

    /// <summary>The components the app's code hid, which stay hidden when the screen comes back.</summary>
    private readonly List<Component> _hidden = [];

    /// <summary>The text areas of the layout: the screen shows its keyboard while one edits.</summary>
    private readonly List<TextArea> _textAreas = [];

    /// <summary>The fields of the layout on the screen, not in a dialog: the screen shows its keyboard while one edits.</summary>
    private readonly List<TextField> _fields = [];

    /// <summary>The pages of the layout, in the file's order. None for a screen whose elements are always shown.</summary>
    private readonly List<LayoutPage> _pages = [];

    /// <summary>The page the loader is building, whose elements the components it creates are of. Null outside a page.</summary>
    private LayoutPage? _building;

    /// <summary>The page shown: the first of the file until the app's code shows another. Null for a layout with no page.</summary>
    private LayoutPage? _shownPage;

    private readonly Func<string, Wasm4Console> _loadCartridge;

    private readonly Func<INetwork> _openNetwork;

    /// <summary>The layout's file, for a message.</summary>
    public string File { get; }

    /// <summary>The width a component has when it spans the screen between its margins.</summary>
    public int ContentWidth { get; }

    /// <summary>The screen's title.</summary>
    public string Title { get; internal set; } = string.Empty;

    /// <summary>What the top of the screen says now: the title of the page shown when it has one, the screen's otherwise.</summary>
    public string ShownTitle => _shownPage?.Title ?? Title;

    /// <summary>
    /// Whether the screen takes the panel but the navigation bar (fullScreen="true"): it then has
    /// no title, and its elements touch its edges and each other.
    /// </summary>
    public bool FullScreen { get; internal set; }

    /// <summary>The elements of the screen, top to bottom, for the screen's stack.</summary>
    public List<LayoutNode> Nodes { get; } = [];

    /// <summary>Every component of the layout, to make a child of the screen.</summary>
    public List<Component> Components { get; } = [];

    /// <summary>The dialogs of the layout, which the screen shows over its components, one at a time.</summary>
    public List<Dialog> Dialogs { get; } = [];

    /// <summary>The dialog the app's code or the finger left open, null for none.</summary>
    public Dialog? OpenDialog { get; private set; }

    /// <summary>
    /// The event Back raises in place of leaving the screen (onBack="back"), null when the
    /// file names none.
    /// </summary>
    public string? BackEvent { get; internal set; }

    /// <summary>
    /// The event the system raises when it gives the app a file to open (onOpen="open"), null
    /// when the file names none.
    /// </summary>
    public string? OpenEvent { get; internal set; }

    /// <summary>The app's code asked to leave its screen. The screen clears it once it has.</summary>
    public bool LeaveRequested { get; set; }

    /// <summary>Called with the name the file gives an event (onClick="endTask") when it happens.</summary>
    public Action<string>? Event { get; set; }

    private AppLayout(string file, int contentWidth, Func<string, Wasm4Console> loadCartridge, Func<INetwork> openNetwork)
    {
        File = file;
        ContentWidth = contentWidth;
        _loadCartridge = loadCartridge;
        _openNetwork = openNetwork;
    }

    /// <summary>Builds the components of a layout file.</summary>
    /// <param name="file">The file's name, for a message.</param>
    /// <param name="xml">The file's text.</param>
    /// <param name="contentWidth">The width a component has when it spans the screen between its margins.</param>
    /// <param name="loadCartridge">
    /// Gives a console with the cartridge of that name in it, for a Wasm4 of the file. It
    /// throws when the app's package has no such cartridge, or may not run one.
    /// </param>
    /// <param name="openNetwork">
    /// Gives the network a WebView of the file loads its page with. It throws when the app's
    /// package may not show a web page.
    /// </param>
    /// <exception cref="InvalidDataException">
    /// The file is wrong, or names a cartridge that could not be loaded, or holds a WebView its
    /// package may not show: the message names the file and says why. No component is left behind.
    /// </exception>
    public static AppLayout Parse(string file, string xml, int contentWidth, Func<string, Wasm4Console> loadCartridge, Func<INetwork> openNetwork)
    {
        AppLayout layout = new(file, contentWidth, loadCartridge, openNetwork);
        try
        {
            NanoXMLNode? root;
            try
            {
                root = new NanoXMLDocument(xml).RootNode;
            }
            catch (XMLParsingException ex)
            {
                throw layout.Error(ex.Message);
            }

            if (root is null || root.Name != "Screen")
            {
                throw layout.Error("the root element must be <Screen>.");
            }

            LayoutLoader.BuildScreen(root, layout);

            // The first page is the one shown, and the components of the others are hidden.
            layout.HideHidden();
            return layout;
        }
        catch
        {
            // A component registers with the window manager when it is created: one left behind
            // would be drawn on its own, over the screen.
            layout.Dispose();
            throw;
        }
    }

    public AppElement? Find(string id)
    {
        return _elements.TryGetValue(id, out AppElement? element) ? element : null;
    }

    public void Leave()
    {
        LeaveRequested = true;
    }

    /// <summary>Opens a dialog of the layout, in place of the one that is open.</summary>
    public void Open(Dialog dialog)
    {
        OpenDialog = dialog;
    }

    /// <summary>Closes a dialog of the layout. Nothing when it is not the one open.</summary>
    public void Close(Dialog dialog)
    {
        if (ReferenceEquals(dialog, OpenDialog))
        {
            OpenDialog = null;
        }
    }

    /// <summary>
    /// Shows or hides a component of the layout: the others take or leave its place. A component
    /// of a page that is not the one shown shows with its page.
    /// </summary>
    public void SetShown(Component component, bool shown)
    {
        if (shown)
        {
            _hidden.Remove(component);
        }
        else if (!_hidden.Contains(component))
        {
            _hidden.Add(component);
        }

        component.Visible = shown && IsOnShownPage(component);
    }

    /// <summary>Shows a page of the layout, in place of the one shown.</summary>
    public void ShowPage(LayoutPage page)
    {
        _shownPage = page;
        HideHidden();
    }

    /// <summary>
    /// Shows the page that is shown and hides the others, then hides again what the app's
    /// code hid. A screen that is shown shows every component it holds: it calls this once it is.
    /// </summary>
    public void HideHidden()
    {
        // A page's node shows or hides every component of the page.
        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Node.Visible = ReferenceEquals(_pages[i], _shownPage);
        }

        for (int i = 0; i < _hidden.Count; i++)
        {
            _hidden[i].Visible = false;
        }
    }

    /// <summary>Whether the layout has a text area or a field on the screen: its screen then has a keyboard for them.</summary>
    public bool HasKeyboard => _textAreas.Count > 0 || _fields.Count > 0;

    /// <summary>Whether a text area or a field that is shown takes the keys: the screen shows its keyboard while one does.</summary>
    public bool IsEditing
    {
        get
        {
            for (int i = 0; i < _textAreas.Count; i++)
            {
                if (_textAreas[i].IsEditing && _textAreas[i].Visible)
                {
                    return true;
                }
            }

            for (int i = 0; i < _fields.Count; i++)
            {
                if (_fields[i].IsEditing && _fields[i].Visible)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gives the text areas the screen's keyboard, whose Shift they turn on at the start of a line.</summary>
    public void UseKeyboard(TouchKeyboard keyboard)
    {
        for (int i = 0; i < _textAreas.Count; i++)
        {
            _textAreas[i].Keyboard = keyboard;
        }
    }

    /// <summary>
    /// Has every text area and field that takes the keys stop: the screen then hides its
    /// keyboard. A field gives back the text it held before: only Enter keeps what was typed.
    /// </summary>
    /// <returns>True when one did.</returns>
    public bool StopEditing()
    {
        bool stopped = false;
        for (int i = 0; i < _textAreas.Count; i++)
        {
            TextArea area = _textAreas[i];
            if (area.IsEditing && area.Visible)
            {
                area.IsEditing = false;
                stopped = true;
            }
        }

        for (int i = 0; i < _fields.Count; i++)
        {
            TextField field = _fields[i];
            if (field.IsEditing && field.Visible)
            {
                field.Cancel();
                stopped = true;
            }
        }

        return stopped;
    }

    /// <summary>
    /// A finger that goes down elsewhere than on the field that edits and on the keyboard ends
    /// the editing, as a tap beside an address bar does: the field gives back its text.
    /// </summary>
    /// <returns>True when a field stopped.</returns>
    public bool StopFieldsPressedOutside(int x, int y, Component? keyboard)
    {
        if (keyboard is not null && keyboard.Visible && keyboard.IsInside(x, y))
        {
            return false;
        }

        bool stopped = false;
        for (int i = 0; i < _fields.Count; i++)
        {
            TextField field = _fields[i];
            if (field.IsEditing && field.Visible && !field.IsInside(x, y))
            {
                field.Cancel();
                stopped = true;
            }
        }

        return stopped;
    }

    /// <summary>Remembers the sizes the components were placed with.</summary>
    public void MarkPlaced()
    {
        for (int i = 0; i < _controlNodes.Count; i++)
        {
            _controlNodes[i].MarkPlaced();
        }
    }

    /// <summary>
    /// Whether a component wants another size since the components were placed (a label's new
    /// text): the others have to move.
    /// </summary>
    public bool ChangedSincePlaced()
    {
        for (int i = 0; i < _controlNodes.Count; i++)
        {
            if (_controlNodes[i].ChangedSincePlaced())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Frees the components of a layout that was never put on a screen.</summary>
    public void Dispose()
    {
        for (int i = 0; i < Components.Count; i++)
        {
            Components[i].Dispose();
        }

        for (int i = 0; i < Dialogs.Count; i++)
        {
            Dialogs[i].Dispose();
        }

        Components.Clear();
        Dialogs.Clear();
        Nodes.Clear();
    }

    /// <summary>Takes a component the loader created, and gives the node that places it.</summary>
    internal ControlNode AddComponent(Component component)
    {
        Components.Add(component);
        _building?.Components.Add(component);
        ControlNode node = new(component);
        _controlNodes.Add(node);
        return node;
    }

    /// <summary>
    /// Starts a page: the components the loader creates are its own until
    /// <see cref="ClosePage"/>. The first page of a layout is the one shown.
    /// </summary>
    /// <param name="node">What places the page's elements.</param>
    /// <param name="title">What the top of the screen says while the page is shown, null for the screen's own title.</param>
    internal LayoutPage AddPage(StackNode node, string? title)
    {
        LayoutPage page = new(node, title);
        _pages.Add(page);
        _shownPage ??= page;
        _building = page;
        return page;
    }

    /// <summary>Ends the page the loader was building.</summary>
    internal void ClosePage()
    {
        _building = null;
    }

    /// <summary>Takes a text area the loader created, once it is a component of the layout.</summary>
    internal void AddTextArea(TextArea area)
    {
        _textAreas.Add(area);
    }

    /// <summary>Takes a field the loader put on the screen, once it is a component of the layout.</summary>
    internal void AddField(TextField field)
    {
        _fields.Add(field);
    }

    /// <summary>Takes a component the loader created and something else places: the row of a card.</summary>
    internal void AddPlacedComponent(Component component)
    {
        Components.Add(component);
    }

    /// <summary>Whether a component is of the page shown, or of no page.</summary>
    private bool IsOnShownPage(Component component)
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            if (_pages[i].Components.Contains(component))
            {
                return ReferenceEquals(_pages[i], _shownPage);
            }
        }

        return true;
    }

    /// <summary>Makes an element reachable by its id.</summary>
    /// <exception cref="InvalidDataException">Another element has that id.</exception>
    internal void Register(AppElement element)
    {
        if (!_elements.TryAdd(element.Id, element))
        {
            throw Error($"two elements have the id '{element.Id}'.");
        }
    }

    /// <summary>The network a WebView of the layout loads its page with.</summary>
    /// <exception cref="InvalidDataException">The package may not show a web page.</exception>
    internal INetwork OpenNetwork()
    {
        try
        {
            return _openNetwork();
        }
        catch (InvalidDataException ex)
        {
            throw Error($"a <WebView> was not made: {ex.Message}");
        }
    }

    /// <summary>A console with a cartridge of the app's package in it.</summary>
    /// <exception cref="InvalidDataException">The cartridge could not be loaded.</exception>
    internal Wasm4Console LoadCartridge(string cartridge)
    {
        try
        {
            return _loadCartridge(cartridge);
        }
        catch (Exception ex) when (ex is WasmException or IOException or InvalidDataException)
        {
            // No such file in the package, a package that may not run a cartridge, or a module
            // the console cannot run.
            throw Error($"the cartridge '{cartridge}' was not loaded: {ex.Message}");
        }
    }

    /// <summary>What a component calls for an event the file names, null when the file names none.</summary>
    internal Action? Handler(string? name)
    {
        if (name is null)
        {
            return null;
        }

        return () => Event?.Invoke(name);
    }

    internal InvalidDataException Error(string message)
    {
        return new InvalidDataException($"{File}: {message}");
    }
}
