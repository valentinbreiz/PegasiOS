// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Layout;
using Aura.UI.Parser;
using Aura.UI.Skin;
using PegasiOS.Shell.Controls;
using PegasiOS.Wasm4;

namespace PegasiOS.Shell.Layout;

/// <summary>
/// Builds the controls of a layout file. The elements it knows:
/// <list type="bullet">
/// <item>Screen, the root: title, onBack (Back was pressed: the screen is left only when the
/// app's code asks for it). Its elements are stacked top to bottom.</item>
/// <item>Label: id, text, color ("text", the default, or "dim").</item>
/// <item>Button: id, text, onClick. It fills the screen's width, or its share of a horizontal Stack.</item>
/// <item>Card, a panel of Row elements. Row: id, label (on the left), text (the value, on the right).
/// A Row can hold a Switch, on its right in place of its text: it then has a label only.</item>
/// <item>Switch, in a Row: id, checked ("true" or "false", the default), onChange (a tap turned it).</item>
/// <item>Slider, from 0 to 100: id, value (where its knob starts, 0 by default), onChange (the finger moved the knob).</item>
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
/// <item>Stack, of Labels and Buttons: orientation ("vertical", the default, or "horizontal"), spacing.</item>
/// <item>AuraButton, a button of the UI kit as Aura draws it: id, text, onClick.</item>
/// <item>TextBox, the UI kit's, which a keyboard types in: id, text (what it holds at first), onEnter.</item>
/// <item>Wasm4, the screen of a WASM-4 console: id, cartridge (the file of the app's package the
/// console runs), scale (how many pixels of the panel a pixel of the console takes each way: the
/// most the screen has room for by default). It is centered.</item>
/// <item>GamePad, four directions and two action buttons the app reads: id, a and b (what the two
/// action buttons say, "A" and "B" by default).</item>
/// </list>
/// An element or an attribute it does not know is an error that names it, as a mistyped one would be.
/// </summary>
internal static class LayoutLoader
{
    private const int ButtonHeight = 88;
    private const int ButtonPadding = 24;

    /// <summary>The heights of the kit's own components, which its skin is drawn for.</summary>
    private const int AuraButtonHeight = 72;
    private const int TextBoxHeight = 48;

    /// <summary>Space between a row's switch and the right edge of its card.</summary>
    private const int AccessoryPadding = 20;
    private const int DefaultSpacing = 24;
    private const int DefaultListRows = 4;

    /// <summary>Space between a dialog and each side of the screen's content.</summary>
    private const int DialogMargin = 24;
    private const string DefaultCancelText = "Cancel";

    /// <summary>Builds the elements of the root element, into the layout.</summary>
    /// <exception cref="InvalidDataException">The file is wrong.</exception>
    public static void BuildScreen(NanoXMLNode screen, AppLayout layout)
    {
        CheckAttributes(screen, layout, "title", "onBack");
        layout.Title = Attribute(screen, "title") ?? throw layout.Error("<Screen> has no title.");
        layout.BackEvent = Attribute(screen, "onBack");

        foreach (NanoXMLNode element in screen.SubNodes)
        {
            if (element.Name == "Dialog")
            {
                // Over the screen, and in no place among its elements.
                BuildDialog(element, layout);
                continue;
            }

            layout.Nodes.Add(element.Name == "Stack" ? BuildStack(element, layout) : BuildControl(element, layout, false));
        }
    }

    private static StackNode BuildStack(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "orientation", "spacing");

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

        foreach (NanoXMLNode child in element.SubNodes)
        {
            if (child.Name != "Label" && child.Name != "Button")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Stack>: a Stack holds Labels and Buttons.");
            }

            stack.Children.Add(BuildControl(child, layout, horizontal));
        }

        return stack;
    }

    /// <param name="shares">True in a horizontal Stack, whose width the element shares with the others.</param>
    private static LayoutNode BuildControl(NanoXMLNode element, AppLayout layout, bool shares)
    {
        switch (element.Name)
        {
            case "Label":
                return BuildLabel(element, layout);
            case "Button":
                return BuildButton(element, layout, shares);
            case "Card":
                return BuildCard(element, layout);
            case "Switch":
                throw layout.Error("<Switch> is not in a <Row>: a Switch sits on the right of a Row of a Card.");
            case "Slider":
                return BuildSlider(element, layout);
            case "ListBox":
                return BuildList(element, layout);
            case "CommandBar":
                return BuildCommandBar(element, layout);
            case "Command":
                throw layout.Error("<Command> is not in a <CommandBar>.");
            case "TextField":
                throw layout.Error("<TextField> is not in a <Dialog>.");
            case "AuraButton":
                return BuildAuraButton(element, layout);
            case "TextBox":
                return BuildTextBox(element, layout);
            case "Wasm4":
                return BuildWasm4(element, layout);
            case "GamePad":
                return BuildGamePad(element, layout);
            default:
                throw layout.Error($"unknown element <{element.Name}>.");
        }
    }

    private static ControlNode BuildLabel(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "text", "color");

        Label label = new(Attribute(element, "text") ?? string.Empty, TextColor(element, layout), 0, 0);
        ControlNode node = layout.AddControl(label);
        node.HorizontalAlignment = Alignment.Start;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new LabelElement(id, label));
        }

        return node;
    }

    private static ControlNode BuildButton(NanoXMLNode element, AppLayout layout, bool shares)
    {
        CheckAttributes(element, layout, "id", "text", "onClick");

        string text = Attribute(element, "text") ?? string.Empty;
        int width = Gui.Font.MeasureString(text) + (ButtonPadding * 2);
        TouchButton button = new(text, 0, 0, width, ButtonHeight)
        {
            Click = layout.Handler(Attribute(element, "onClick"))
        };

        ControlNode node = layout.AddControl(button);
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

        List<ListRow> rows = [];
        List<Switch?> switches = [];
        foreach (NanoXMLNode child in element.SubNodes)
        {
            if (child.Name != "Row")
            {
                throw layout.Error($"<{child.Name}> cannot be in a <Card>: a Card holds Rows.");
            }

            CheckAttributes(child, layout, "id", "label", "text");
            string label = Attribute(child, "label") ?? throw layout.Error("<Row> has no label.");
            string? id = Attribute(child, "id");
            string? text = Attribute(child, "text");

            NanoXMLNode? accessory = RowSwitch(child, layout);
            if (accessory is not null && (id is not null || text is not null))
            {
                throw layout.Error("a <Row> with a <Switch> has a label only: the switch is in the place of its text, and the id goes on the switch.");
            }

            ListRow row = new(label, text ?? string.Empty, 0, 0, layout.ContentWidth);
            layout.AddPlacedControl(row);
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
            layout.Controls.Remove(rows[i]);

            Switch? control = switches[i];
            if (control is not null)
            {
                card.AddAccessory(rows[i], control, AccessoryPadding);
                layout.Controls.Remove(control);
            }
        }

        ControlNode node = layout.AddControl(card);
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

        Switch control = new(0, 0, Flag(element, "checked", layout))
        {
            Changed = layout.Handler(Attribute(element, "onChange"))
        };

        layout.AddPlacedControl(control);

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new SwitchElement(id, control));
        }

        return control;
    }

    private static ControlNode BuildSlider(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "value", "onChange");

        int value = Number(element, "value", 0, layout);
        if (value > TouchSlider.Maximum)
        {
            throw layout.Error($"value=\"{value}\": a <Slider> goes from 0 to {TouchSlider.Maximum}.");
        }

        TouchSlider slider = new(0, 0, layout.ContentWidth)
        {
            Value = value,
            Changed = layout.Handler(Attribute(element, "onChange"))
        };

        ControlNode node = layout.AddControl(slider);
        node.HorizontalAlignment = Alignment.Stretch;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new SliderElement(id, slider));
        }

        return node;
    }

    private static ControlNode BuildAuraButton(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "text", "onClick");

        Button button = new(Attribute(element, "text") ?? string.Empty, 0, 0, layout.ContentWidth, AuraButtonHeight)
        {
            Click = layout.Handler(Attribute(element, "onClick"))
        };

        ControlNode node = layout.AddControl(button);
        node.HorizontalAlignment = Alignment.Stretch;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new AuraButtonElement(id, button));
        }

        return node;
    }

    private static ControlNode BuildTextBox(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "text", "onEnter");

        TextBox box = new(0, 0, layout.ContentWidth, TextBoxHeight, Attribute(element, "text") ?? string.Empty)
        {
            Enter = layout.Handler(Attribute(element, "onEnter"))
        };

        ControlNode node = layout.AddControl(box);
        node.HorizontalAlignment = Alignment.Stretch;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new TextBoxElement(id, box));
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

        ControlNode node = layout.AddControl(list);
        node.HorizontalAlignment = Alignment.Stretch;
        if (fills)
        {
            node.Height = LayoutNode.Star;
        }

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new ListElement(id, list));
        }

        return node;
    }

    private static ControlNode BuildCommandBar(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "hidden");

        CommandBar bar = new(0, 0, layout.ContentWidth);
        ControlNode node = layout.AddControl(bar);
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

        // The cartridge first: one that is not loaded leaves no control behind.
        Wasm4Console console = layout.LoadCartridge(cartridge);
        GameView view = new(0, 0, scale);
        ControlNode node = layout.AddControl(view);
        node.HorizontalAlignment = Alignment.Center;

        string? id = Attribute(element, "id");
        if (id is not null)
        {
            layout.Register(new Wasm4Element(id, view, console));
        }

        return node;
    }

    private static ControlNode BuildGamePad(NanoXMLNode element, AppLayout layout)
    {
        CheckAttributes(element, layout, "id", "a", "b");

        GamePad pad = new(layout.ContentWidth, ActionName(element, "a", "A", layout), ActionName(element, "b", "B", layout));
        ControlNode node = layout.AddControl(pad);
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
