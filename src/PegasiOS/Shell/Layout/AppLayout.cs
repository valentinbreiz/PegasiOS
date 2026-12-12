// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.IO;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Parser;
using Aura.UI.Touch;
using PegasiOS.Apps;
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

    private readonly Func<string, Wasm4Console> _loadCartridge;

    /// <summary>The layout's file, for a message.</summary>
    public string File { get; }

    /// <summary>The width a component has when it spans the screen between its margins.</summary>
    public int ContentWidth { get; }

    /// <summary>The screen's title.</summary>
    public string Title { get; internal set; } = string.Empty;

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

    /// <summary>The app's code asked to leave its screen. The screen clears it once it has.</summary>
    public bool LeaveRequested { get; set; }

    /// <summary>Called with the name the file gives an event (onClick="endTask") when it happens.</summary>
    public Action<string>? Event { get; set; }

    private AppLayout(string file, int contentWidth, Func<string, Wasm4Console> loadCartridge)
    {
        File = file;
        ContentWidth = contentWidth;
        _loadCartridge = loadCartridge;
    }

    /// <summary>Builds the components of a layout file.</summary>
    /// <param name="file">The file's name, for a message.</param>
    /// <param name="xml">The file's text.</param>
    /// <param name="contentWidth">The width a component has when it spans the screen between its margins.</param>
    /// <param name="loadCartridge">
    /// Gives a console with the cartridge of that name in it, for a Wasm4 of the file. It
    /// throws when the app's package has no such cartridge, or may not run one.
    /// </param>
    /// <exception cref="InvalidDataException">
    /// The file is wrong, or names a cartridge that could not be loaded: the message names the
    /// file and says why. No component is left behind.
    /// </exception>
    public static AppLayout Parse(string file, string xml, int contentWidth, Func<string, Wasm4Console> loadCartridge)
    {
        AppLayout layout = new(file, contentWidth, loadCartridge);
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

    /// <summary>Shows or hides a component of the layout: the others take or leave its place.</summary>
    public void SetShown(Component component, bool shown)
    {
        component.Visible = shown;
        if (shown)
        {
            _hidden.Remove(component);
        }
        else if (!_hidden.Contains(component))
        {
            _hidden.Add(component);
        }
    }

    /// <summary>
    /// Hides again what the app's code hid. A screen that is shown shows every component it
    /// holds: it calls this once it is.
    /// </summary>
    public void HideHidden()
    {
        for (int i = 0; i < _hidden.Count; i++)
        {
            _hidden[i].Visible = false;
        }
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
        ControlNode node = new(component);
        _controlNodes.Add(node);
        return node;
    }

    /// <summary>Takes a component the loader created and something else places: the row of a card.</summary>
    internal void AddPlacedComponent(Component component)
    {
        Components.Add(component);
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
