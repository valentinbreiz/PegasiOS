// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Parser;
using Aura.UI.Skin;
using Aura.UI.Touch;
using PegasiOS.Network;
using PegasiOS.Shell.Components;
using PegasiOS.Shell.Layout.Elements;
using PegasiOS.Wasm4;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// Builds the components of a layout file. The elements it knows:
/// <list type="bullet">
/// <item>Screen, the root: title, onBack (Back was pressed: the screen is left only when the
/// app's code asks for it), onOpen (the system gave the app a file to open, whose path the
/// app's code asks for), fullScreen ("true": the screen takes the panel but the navigation bar,
/// with no title and no status bar, and its elements touch its edges and each other). Its
/// elements are stacked top to bottom.</item>
/// <item>Page, elements of the screen that are shown together: id, title (what the top of the
/// screen says while the page is shown: the screen's own title without it). A screen shows
/// one of its pages at a time, the first of the file at the start, and the app's code shows
/// another. It holds what a Screen holds, but a Page or a Dialog.</item>
/// <item>Label: id, text, color ("text", the default, or "dim"), wrap ("true": a text longer
/// than the screen is wide goes on several lines), fill ("true": it takes the height the
/// screen has left, and what follows it sits at the bottom).</item>
/// <item>Button: id, text, onClick. It fills the screen's width, or its share of a horizontal
/// Stack. It can show how far what it started is. One with an icon (one of the commands'
/// pictures) in place of a text is a square that shows it: icon, onClick.</item>
/// <item>Card, a panel of Row elements. Row: id, label (on the left), text (the value, on the right),
/// onClick (a tap on the row: it lights up under the finger and shows an arrow). A Row can hold a
/// Switch, on its right in place of its text: it then has a label only.</item>
/// <item>Switch, in a Row: id, checked ("true" or "false", the default), onChange (a tap turned it).</item>
/// <item>Swatches, a grid of colors a finger picks one of, which the app's code gives: id, rows (how
/// many rows of colors it has room for, 2 by default), onChange (a tap chose another color).</item>
/// <item>ListBox, which a finger scrolls: id, rows (how many rows of one line it has room for, 4 by
/// default) or fill ("true": it takes the height the screen has left), onChange (a tap selected
/// another row), onTap (a row was tapped), onHold (a finger stayed on a row), onMark (a tap
/// turned a row's mark, while the list is marking), onEnd (the list is within its own height
/// of its last row: the time to add the rows that follow).</item>
/// <item>CommandBar, of one to five Command elements: id, hidden ("true": it is not shown until
/// the app's code shows it). Command: id, icon (the name of one of the system's pictures for a
/// command), text (the word under it), onClick.</item>
/// <item>Dialog, shown over the screen when the app's code opens it: id, title, text, accept
/// (what the button that goes on says: without it the dialog only tells), cancel (what its
/// other button says, "Cancel" by default), onAccept. It can hold one TextField, which the
/// keyboard on the screen types in: id.</item>
/// <item>TextField on the screen, one line a tap edits with the keyboard at the screen's bottom,
/// its text selected: id, hint (what it says while it is empty), onSubmit (Enter was typed: the
/// editing ends and the text stays). Back, or a tap elsewhere, ends the editing and gives back
/// the text it held. It fills the screen's width, or what a horizontal Stack leaves.</item>
/// <item>TextArea, a text of many lines a finger scrolls and a tap edits, with the keyboard at
/// the screen's bottom while it does: id, onChange (keys changed the text). It takes the height
/// the screen has left, above the keyboard while it is shown.</item>
/// <item>Stack, of Labels, Buttons and TextFields: orientation ("vertical", the default, or
/// "horizontal"), spacing, padding (the space around them, 0 by default).</item>
/// <item>Wasm4, the screen of a WASM-4 console: id, cartridge (the file of the app's package the
/// console runs), scale (how many pixels of the panel a pixel of the console takes each way: the
/// most the screen has room for by default). It is centered.</item>
/// <item>GamePad, four directions and two action buttons the app reads: id, a and b (what the two
/// action buttons say, "A" and "B" by default).</item>
/// <item>WebView, a web page the system downloads, runs and paints: id, address (the page opened
/// first), onChange (the page shown is at another address: a link, a redirect, a form). A
/// finger taps it and drags it to scroll it. It takes the height the screen has left. Its
/// package asks for it with the "web" interface.</item>
/// </list>
/// An element or an attribute it does not know is an error that names it, as a mistyped one would be.
/// </summary>
internal static class LayoutLoader
{
    private const int ButtonHeight = 88;
    private const int ButtonPadding = 24;

    /// <summary>The side of a Button that shows an icon: a field's height, so it sits beside one.</summary>
    private const int IconButtonSize = TextField.FieldHeight;

    private const int DefaultSpacing = 24;
    private const int DefaultListRows = 4;
    private const int DefaultSwatchRows = 2;

    /// <summary>Space between a row's switch and the right edge of its card.</summary>
    private const int AccessoryPadding = 20;

    /// <summary>Space between a dialog and each side of the screen's content.</summary>
    private const int DialogMargin = 24;
    private const string DefaultCancelText = "Cancel";

    /// <summary>Builds the elements of the root element, into the layout.</summary>
    /// <exception cref="InvalidDataException">The file is wrong.</exception>
    public static void BuildScreen(NanoXMLNode screen, AppLayout layout)
    {
        CheckAttributes(screen, layout, "title", "onBack", "onOpen", "fullScreen");
        layout.Title = Attribute(screen, "title") ?? throw layout.Error("<Screen> has no title.");
        layout.FullScreen = Flag(screen, "fullScreen", layout);
        layout.BackEvent = Attribute(screen, "onBack");
        layout.OpenEvent = Attribute(screen, "onOpen");

        foreach (NanoXMLNode element in screen.SubNodes)
        {
            switch (element.Name)
            {
                case "Dialog":
                    // Over the screen, and in no place among its elements.
                    BuildDialog(element, layout);
                    break;
                case "Page":
                    layout.Nodes.Add(BuildPage(element, layout));
                    break;
                default:
                    layout.Nodes.Add(BuildElement(element, layout));
                    break;
            }
        }
    }

    /// <summary>An element a Screen or a Page stacks: a Stack, or a component.</summary>
    private static LayoutNode BuildElement(NanoXMLNode element, AppLayout layout)
    {
        return element.Name == "Stack" ? BuildStack(element, layout) : BuildComponent(element, layout, false);
    }

    private static StackNode BuildPage(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "title");
        string id = Attribute(element, "id") ?? throw layout.Error("<Page> has no id: nothing could show it.");

        // Its elements are stacked as the screen's are, and take the screen's place.
        StackNode stack = new()
        {
            Spacing = DefaultSpacing,
            HorizontalAlignment = Alignment.Stretch
        };

        LayoutPage page = layout.AddPage(stack, Attribute(element, "title"));
        foreach (NanoXMLNode child in element.SubNodes)
        {
            if (child.Name is "Page" or "Dialog")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Page>: it is the screen's.");
            }

            LayoutNode node = BuildElement(child, layout);
            stack.Children.Add(node);

            // A page with an element that fills takes the height the screen has left.
            if (node.Height == LayoutNode.Star)
            {
                stack.Height = LayoutNode.Star;
            }
        }

        layout.ClosePage();
        layout.Register(new PageElement(id, layout, page));
        return stack;
    }

    private static StackNode BuildStack(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "orientation", "spacing", "padding");

        string orientation = Attribute(element, "orientation") ?? "vertical";
        if (orientation != "vertical" && orientation != "horizontal")
        {
            throw layout.Error($"orientation=\"{orientation}\" is neither vertical nor horizontal.");
        }

        bool horizontal = orientation == "horizontal";
        StackNode stack = new()
        {
            Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = Number(element, "spacing", DefaultSpacing, layout),
            HorizontalAlignment = Alignment.Stretch
        };

        int padding = Number(element, "padding", 0, layout);
        stack.Padding = new Thickness(padding, padding, padding, padding);
        foreach (NanoXMLNode child in element.SubNodes)
        {
            if (child.Name is not ("Label" or "Button" or "TextField"))
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Stack>: a Stack holds Labels, Buttons and TextFields.");
            }

            stack.Children.Add(BuildComponent(child, layout, horizontal));
        }

        return stack;
    }

    /// <param name="shares">True in a horizontal Stack, whose width the element shares with the others.</param>
    private static LayoutNode BuildComponent(NanoXMLNode element, AppLayout layout, bool shares)
    {
        switch (element.Name)
        {
            case "Label":
                return BuildLabel(element, layout);
            case "Button":
                return BuildButton(element, layout, shares);
            case "Card":
                return BuildCard(element, layout);
            case "ListBox":
                return BuildList(element, layout);
            case "Swatches":
                return BuildSwatches(element, layout);
            case "Switch":
                throw layout.Error("<Switch> is not in a <Row>: a Switch sits on the right of a Row of a Card.");
            case "CommandBar":
                return BuildCommandBar(element, layout);
            case "Command":
                throw layout.Error("<Command> is not in a <CommandBar>.");
            case "TextField":
                return BuildTextField(element, layout, shares);
            case "TextArea":
                return BuildTextArea(element, layout);
            case "Wasm4":
                return BuildWasm4(element, layout);
            case "GamePad":
                return BuildGamePad(element, layout);
            case "WebView":
                return BuildWebView(element, layout);
            default:
                throw layout.Error($"unknown element <{element.Name}>.");
        }
    }

    private static LayoutNode BuildLabel(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "text", "color", "wrap", "fill");

        string text = Attribute(element, "text") ?? string.Empty;
        int wrapWidth = Flag(element, "wrap", layout) ? layout.ContentWidth : 0;
        Label label = new(LabelElement.Lines(text, wrapWidth), TextColor(element, layout), 0, 0);
        ControlNode node = layout.AddComponent(label);
        node.HorizontalAlignment = Alignment.Start;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new LabelElement(id, label, text, wrapWidth));
        }

        if (!Flag(element, "fill", layout))
        {
            return node;
        }

        // The label keeps the size of its text, at the top of the height the screen has left.
        StackNode filler = new()
        {
            Height = LayoutNode.Star,
            HorizontalAlignment = Alignment.Stretch
        };
        filler.Children.Add(node);
        return filler;
    }

    private static ControlNode BuildButton(NanoXMLNode element, AppLayout layout, bool shares)
    {
        if (Attribute(element, "icon") is not null)
        {
            return BuildIconButton(element, layout);
        }

        CheckAttributes(element, layout, "id", "text", "onClick");

        string text = Attribute(element, "text") ?? string.Empty;
        int width = Gui.Font.MeasureString(text) + (ButtonPadding * 2);
        ProgressButton button = new(text, 0, 0, width, ButtonHeight)
        {
            Click = layout.Handler(Attribute(element, "onClick"))
        };

        ControlNode node = layout.AddComponent(button);
        if (shares)
        {
            node.Width = LayoutNode.Star;
        }
        else
        {
            node.HorizontalAlignment = Alignment.Stretch;
        }

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new ButtonElement(id, button));
        }

        return node;
    }

    private static ControlNode BuildCard(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout);

        List<CardRow> rows = [];
        List<Switch?> switches = [];
        foreach (NanoXMLNode child in element.SubNodes)
        {
            if (child.Name != "Row")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Card>: a Card holds Rows.");
            }

            CheckAttributes(child, layout, "id", "label", "text", "onClick");
            string label = Attribute(child, "label") ?? throw layout.Error("<Row> has no label.");
            string? id = Attribute(child, "id");
            string? text = Attribute(child, "text");
            string? click = Attribute(child, "onClick");

            NanoXMLNode? accessory = RowSwitch(child, layout);
            if (accessory is not null && (id is not null || text is not null || click is not null))
            {
                throw layout.Error("a <Row> with a <Switch> has a label only: the switch is in the place of its text, and the id and onChange go on the switch.");
            }

            CardRow row = new(label, text ?? string.Empty, 0, 0, layout.ContentWidth)
            {
                Click = layout.Handler(click)
            };
            layout.AddPlacedComponent(row);
            rows.Add(row);
            switches.Add(accessory is null ? null : BuildSwitch(accessory, layout));

            if (id is not null)
            {
                layout.Register(new RowElement(id, row));
            }
        }

        // The rows and their switches are the card's children, which places them: the layout
        // owns them only until the card does.
        Card card = Card.OfRows(layout.ContentWidth, rows.ToArray());
        for (int i = 0; i < rows.Count; i++)
        {
            layout.Components.Remove(rows[i]);

            Switch? control = switches[i];
            if (control is not null)
            {
                card.AddAccessory(rows[i], control, AccessoryPadding);
                layout.Components.Remove(control);
            }
        }

        ControlNode node = layout.AddComponent(card);
        node.HorizontalAlignment = Alignment.Stretch;
        return node;
    }

    /// <summary>The Switch a Row holds, null when it holds nothing.</summary>
    private static NanoXMLNode? RowSwitch(NanoXMLNode row, AppLayout layout)
    {
        NanoXMLNode? found = null;
        foreach (NanoXMLNode child in row.SubNodes)
        {
            if (child.Name != "Switch")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Row>: a Row holds a Switch, or nothing.");
            }

            if (found is not null)
            {
                throw layout.Error("a <Row> holds one <Switch> at most.");
            }

            found = child;
        }

        return found;
    }

    private static Switch BuildSwitch(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "checked", "onChange");
        foreach (NanoXMLNode inner in element.SubNodes)
        {
            throw layout.Error($"<{inner.Name}> cannot be in a <Switch>: a Switch holds nothing.");
        }

        Switch control = new(0, 0, Flag(element, "checked", layout))
        {
            Changed = layout.Handler(Attribute(element, "onChange"))
        };

        layout.AddPlacedComponent(control);

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new SwitchElement(id, control));
        }

        return control;
    }

    private static ControlNode BuildSwatches(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "rows", "onChange");

        int rows = Number(element, "rows", DefaultSwatchRows, layout);
        if (rows < 1)
        {
            throw layout.Error($"rows=\"{rows}\": a Swatches has one row of colors at least.");
        }

        Swatches swatches = new(0, 0, layout.ContentWidth, rows)
        {
            Changed = layout.Handler(Attribute(element, "onChange"))
        };

        ControlNode node = layout.AddComponent(swatches);
        node.HorizontalAlignment = Alignment.Stretch;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new SwatchesElement(id, swatches));
        }

        return node;
    }

    private static ControlNode BuildList(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "rows", "fill", "onChange", "onTap", "onHold", "onMark", "onEnd");

        bool fills = Flag(element, "fill", layout);
        if (fills && Attribute(element, "rows") is not null)
        {
            throw layout.Error("a <ListBox> has rows or fills the screen, not both.");
        }

        int rows = Number(element, "rows", DefaultListRows, layout);
        if (rows < 1)
        {
            throw layout.Error($"rows=\"{rows}\": a ListBox shows one row at least.");
        }

        TouchList list = new(0, 0, layout.ContentWidth, rows)
        {
            Changed = layout.Handler(Attribute(element, "onChange")),
            Tapped = layout.Handler(Attribute(element, "onTap")),
            Held = layout.Handler(Attribute(element, "onHold")),
            Marked = layout.Handler(Attribute(element, "onMark")),
            Ended = layout.Handler(Attribute(element, "onEnd"))
        };

        ControlNode node = layout.AddComponent(list);
        node.HorizontalAlignment = Alignment.Stretch;
        if (fills)
        {
            node.Height = LayoutNode.Star;
        }

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new ListBoxElement(id, list));
        }

        return node;
    }

    /// <summary>A Button with an icon in place of a text: a square of a field's height, at its own width in a Stack.</summary>
    private static ControlNode BuildIconButton(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "icon", "onClick");
        string icon = Attribute(element, "icon")!;
        Frame glyph = CommandGlyphs.Find(icon) ?? throw layout.Error($"the system has no icon '{icon}'.");
        GlyphButton button = new(glyph, glyph, 0, 0, IconButtonSize, IconButtonSize)
        {
            Click = layout.Handler(Attribute(element, "onClick"))
        };

        return layout.AddComponent(button);
    }

    /// <param name="shares">True in a horizontal Stack, whose width the field takes what is left of.</param>
    private static ControlNode BuildTextField(NanoXMLNode element, AppLayout layout, bool shares)
    {
        CheckAttributes(element, layout, "id", "hint", "onSubmit");
        foreach (NanoXMLNode inner in element.SubNodes)
        {
            throw layout.Error($"<{inner.Name}> cannot be in a <TextField>: a TextField holds nothing.");
        }

        // It edits once a tap lands on it; Enter ends the editing and keeps the text.
        TextField field = new(0, 0, layout.ContentWidth)
        {
            Hint = Attribute(element, "hint") ?? string.Empty,
            IsEditing = false
        };

        Action? submit = layout.Handler(Attribute(element, "onSubmit"));
        field.Enter = () =>
        {
            field.IsEditing = false;
            submit?.Invoke();
        };

        ControlNode node = layout.AddComponent(field);
        if (shares)
        {
            node.Width = LayoutNode.Star;
        }
        else
        {
            node.HorizontalAlignment = Alignment.Stretch;
        }

        layout.AddField(field);
        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new TextFieldElement(id, field));
        }

        return node;
    }

    private static ControlNode BuildTextArea(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "onChange");
        foreach (NanoXMLNode inner in element.SubNodes)
        {
            throw layout.Error($"<{inner.Name}> cannot be in a <TextArea>: a TextArea holds nothing.");
        }

        // It takes the height the screen has left, which the screen's layout gives it.
        TextArea area = new(0, 0, layout.ContentWidth, TouchKeyboard.BoardHeight)
        {
            Changed = layout.Handler(Attribute(element, "onChange"))
        };

        ControlNode node = layout.AddComponent(area);
        node.HorizontalAlignment = Alignment.Stretch;
        node.Height = LayoutNode.Star;
        layout.AddTextArea(area);

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new TextAreaElement(id, area));
        }

        return node;
    }

    private static ControlNode BuildCommandBar(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "hidden");

        CommandBar bar = new(0, 0, layout.ContentWidth);
        ControlNode node = layout.AddComponent(bar);
        node.HorizontalAlignment = Alignment.Stretch;

        foreach (NanoXMLNode child in element.SubNodes)
        {
            if (child.Name != "Command")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <CommandBar>: a CommandBar holds Commands.");
            }

            if (bar.Count == CommandBar.MaxCommands)
            {
                throw layout.Error($"a <CommandBar> holds {CommandBar.MaxCommands} Commands at most.");
            }

            CheckAttributes(child, layout, "id", "icon", "text", "onClick");
            string icon = Attribute(child, "icon") ?? throw layout.Error("<Command> has no icon.");
            Frame glyph = CommandGlyphs.Find(icon) ?? throw layout.Error($"icon=\"{icon}\": the system has no such picture for a command.");
            Command command = bar.Add(glyph, Attribute(child, "text") ?? string.Empty);
            command.Click = layout.Handler(Attribute(child, "onClick"));

            string? commandId = Attribute(child, "id");
            if (commandId is not null)
            {
                layout.Register(new CommandElement(commandId, command));
            }
        }

        if (bar.Count == 0)
        {
            throw layout.Error("a <CommandBar> holds one Command at least.");
        }

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new CommandBarElement(id, layout, bar));
        }

        if (Flag(element, "hidden", layout))
        {
            layout.SetShown(bar, false);
        }

        return node;
    }

    private static void BuildDialog(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "title", "text", "accept", "cancel", "onAccept");

        string id = Attribute(element, "id") ?? throw layout.Error("<Dialog> has no id: nothing could open it.");
        string title = Attribute(element, "title") ?? throw layout.Error("<Dialog> has no title.");
        string? accept = Attribute(element, "accept");
        if (accept is null && Attribute(element, "onAccept") is not null)
        {
            throw layout.Error($"the <Dialog> '{id}' has an onAccept and no accept: it has no button to go on with.");
        }

        NanoXMLNode? field = DialogField(element, layout);
        if (field is not null)
        {
            CheckAttributes(field, layout, "id");
        }

        Dialog dialog = new(layout.ContentWidth - (DialogMargin * 2), title, accept, Attribute(element, "cancel") ?? DefaultCancelText, field is not null)
        {
            Accepted = layout.Handler(Attribute(element, "onAccept"))
        };

        dialog.Closing = () => layout.Close(dialog);
        dialog.Message = Attribute(element, "text") ?? string.Empty;
        layout.Dialogs.Add(dialog);
        layout.Register(new DialogElement(id, layout, dialog));

        string? fieldId = field is null ? null : Attribute(field, "id");
        if (fieldId is not null && dialog.Field is not null)
        {
            layout.Register(new TextFieldElement(fieldId, dialog.Field));
        }
    }

    /// <summary>The TextField a Dialog holds, null when it holds nothing.</summary>
    private static NanoXMLNode? DialogField(NanoXMLNode dialog, AppLayout layout)
    {
        NanoXMLNode? found = null;
        foreach (NanoXMLNode child in dialog.SubNodes)
        {
            if (child.Name != "TextField")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Dialog>: a Dialog holds a TextField, or nothing.");
            }

            if (found is not null)
            {
                throw layout.Error("a <Dialog> holds one <TextField> at most.");
            }

            found = child;
        }

        return found;
    }

    private static ControlNode BuildWasm4(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "cartridge", "scale");

        string cartridge = Attribute(element, "cartridge") ?? throw layout.Error("<Wasm4> has no cartridge.");
        int largest = layout.ContentWidth / Wasm4Console.ScreenSize;
        int scale = Number(element, "scale", largest, layout);
        if (scale < 1 || scale > largest)
        {
            throw layout.Error($"scale=\"{scale}\": a <Wasm4> has a scale of 1 to {largest} on this screen.");
        }

        // The cartridge first: one that is not loaded leaves no component behind.
        Wasm4Console console = layout.LoadCartridge(cartridge);
        Wasm4View view = new(0, 0, scale);
        ControlNode node = layout.AddComponent(view);
        node.HorizontalAlignment = Alignment.Center;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new Wasm4Element(id, view, console));
        }

        return node;
    }

    private static ControlNode BuildWebView(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "address", "onChange");
        foreach (NanoXMLNode inner in element.SubNodes)
        {
            throw layout.Error($"<{inner.Name}> cannot be in a <WebView>: a WebView holds nothing.");
        }

        string address = Attribute(element, "address") ?? throw layout.Error("<WebView> has no address.");

        // The network first: a package that may not show a page leaves no component behind.
        INetwork network = layout.OpenNetwork();

        // It takes the height the screen has left, which the screen's layout gives it.
        WebView view = new(0, 0, layout.ContentWidth, 0, network, address)
        {
            AddressChanged = layout.Handler(Attribute(element, "onChange"))
        };
        ControlNode node = layout.AddComponent(view);
        node.HorizontalAlignment = Alignment.Stretch;
        node.Height = LayoutNode.Star;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new WebViewElement(id, view));
        }

        return node;
    }

    private static ControlNode BuildGamePad(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "a", "b");

        GamePad pad = new(layout.ContentWidth, ActionName(element, "a", "A", layout), ActionName(element, "b", "B", layout));
        ControlNode node = layout.AddComponent(pad);
        node.HorizontalAlignment = Alignment.Stretch;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new GamePadElement(id, pad));
        }

        return node;
    }

    /// <summary>What an action button of a GamePad says: a few characters, which fit on it.</summary>
    private static string ActionName(NanoXMLNode element, string name, string byDefault, AppLayout layout)
    {
        string text = Attribute(element, name) ?? byDefault;
        if (text.Length < 1 || text.Length > GamePad.MaxActionNameLength)
        {
            throw layout.Error($"{name}=\"{text}\": an action button's name has 1 to {GamePad.MaxActionNameLength} characters.");
        }

        return text;
    }

    /// <summary>A label's color: one of the shell's two text colors, by name.</summary>
    private static Color TextColor(NanoXMLNode element, AppLayout layout)
    {
        string color = Attribute(element, "color") ?? "text";
        switch (color)
        {
            case "text":
                return Palette.Text;
            case "dim":
                return Palette.DimText;
            default:
                throw layout.Error($"color=\"{color}\" is neither text nor dim.");
        }
    }

    /// <summary>The value of an attribute, null when the element does not have it.</summary>
    private static string? Attribute(NanoXMLNode element, string name)
    {
        return element.GetAttribute(name)?.Value;
    }

    /// <summary>An attribute that is "true" or "false": false when the element does not have it.</summary>
    private static bool Flag(NanoXMLNode element, string name, AppLayout layout)
    {
        string value = Attribute(element, name) ?? "false";
        switch (value)
        {
            case "true":
                return true;
            case "false":
                return false;
            default:
                throw layout.Error($"{name}=\"{value}\" is neither true nor false.");
        }
    }

    private static int Number(NanoXMLNode element, string name, int byDefault, AppLayout layout)
    {
        string? value = Attribute(element, name);
        if (value is null)
        {
            return byDefault;
        }

        if (!int.TryParse(value, out int number) || number < 0)
        {
            throw layout.Error($"{name}=\"{value}\" is not a number.");
        }

        return number;
    }

    /// <summary>Refuses an attribute the element does not have.</summary>
    private static void CheckAttributes(NanoXMLNode element, AppLayout layout, params string[] known)
    {
        foreach (NanoXMLAttribute attribute in element.Attributes)
        {
            bool found = false;
            for (int i = 0; i < known.Length; i++)
            {
                found |= known[i] == attribute.Name;
            }

            if (!found)
            {
                throw layout.Error($"<{element.Name}> has no attribute '{attribute.Name}'.");
            }
        }
    }
}
