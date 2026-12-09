// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.IO;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Parser;
using PegasiOS.Apps;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// The screen of an app, built from its layout file: the controls of the shell, placed by the
/// UI kit's layout, and the elements the app's code finds by id. The file is in the format of
/// Aura's layout files, with a Screen where Aura has a Window and the phone's own controls.
/// The app's code draws nothing: it changes what the elements show, and the layout's events
/// call it by the names the file gives them.
/// </summary>
internal sealed class AppLayout : IAppView
{
    private readonly Dictionary<string, AppElement> _elements = [];
    private readonly List<ControlNode> _controlNodes = [];

    /// <summary>The layout's file, for a message.</summary>
    public string File { get; }

    /// <summary>The width a control has when it spans the screen between its margins.</summary>
    public int ContentWidth { get; }

    /// <summary>The screen's title.</summary>
    public string Title { get; internal set; } = string.Empty;

    /// <summary>The elements of the screen, top to bottom, for the screen's stack.</summary>
    public List<LayoutNode> Nodes { get; } = [];

    /// <summary>Every control of the layout, to make a child of the screen.</summary>
    public List<Component> Controls { get; } = [];

    /// <summary>Called with the name the file gives an event (onClick="endTask") when it happens.</summary>
    public Action<string>? Event { get; set; }

    private AppLayout(string file, int contentWidth)
    {
        File = file;
        ContentWidth = contentWidth;
    }

    /// <summary>Builds the controls of a layout file.</summary>
    /// <param name="file">The file's name, for a message.</param>
    /// <param name="xml">The file's text.</param>
    /// <param name="contentWidth">The width a control has when it spans the screen between its margins.</param>
    /// <exception cref="InvalidDataException">
    /// The file is wrong: the message names it and says why. No control is left behind.
    /// </exception>
    public static AppLayout Parse(string file, string xml, int contentWidth)
    {
        AppLayout layout = new(file, contentWidth);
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
            // A control registers with the window manager when it is created: one left behind
            // would be drawn on its own, over the screen.
            layout.Dispose();
            throw;
        }
    }

    public AppElement? Find(string id)
    {
        return _elements.TryGetValue(id, out AppElement? element) ? element : null;
    }

    /// <summary>Remembers the sizes the controls were placed with.</summary>
    public void MarkPlaced()
    {
        for (int i = 0; i < _controlNodes.Count; i++)
        {
            _controlNodes[i].MarkPlaced();
        }
    }

    /// <summary>
    /// Whether a control wants another size since the controls were placed (a label's new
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

    /// <summary>Frees the controls of a layout that was never put on a screen.</summary>
    public void Dispose()
    {
        for (int i = 0; i < Controls.Count; i++)
        {
            Controls[i].Dispose();
        }

        Controls.Clear();
        Nodes.Clear();
    }

    /// <summary>Takes a control the loader created, and gives the node that places it.</summary>
    internal ControlNode AddControl(Component control)
    {
        Controls.Add(control);
        ControlNode node = new(control);
        _controlNodes.Add(node);
        return node;
    }

    /// <summary>Takes a control the loader created and something else places: the row of a card.</summary>
    internal void AddPlacedControl(Component control)
    {
        Controls.Add(control);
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

    /// <summary>What a control calls for an event the file names, null when the file names none.</summary>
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
