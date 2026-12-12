// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using Aura.UI;
using Aura.UI.Components;
using Aura.UI.Skin;
using Cosmos.Kernel.System.Input;

namespace PegasiOS.Shell.Controls;

/// <summary>
/// The keyboard on the screen: letters, and a second page of digits and signs. A tap on a key
/// types it as a key of a real keyboard would, into the keys the shell's controls read, so
/// what takes the keys does not know which keyboard typed. Shift holds for one letter, and
/// Backspace repeats while the finger stays on it.
/// </summary>
internal sealed class Keyboard : Component
{
    private const int KeyHeight = 84;
    private const int KeyGap = 6;
    private const int Padding = 12;
    private const int Rows = 4;

    /// <summary>How many keys the widest row has: what a key's width is counted from.</summary>
    private const int Columns = 10;

    public const int BoardHeight = (Rows * KeyHeight) + ((Rows - 1) * KeyGap) + (Padding * 2);

    /// <summary>How long a finger stays on Backspace before it repeats, and how often it then does.</summary>
    private const long RepeatDelayMilliseconds = 450;
    private const long RepeatPeriodMilliseconds = 70;

    private const string LettersName = "abc";
    private const string SignsName = "123";

    private static readonly string[] s_letters = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];
    private static readonly string[] s_signs = ["1234567890", "@#$%&-+()/", "*\"':;!?,_"];

    private readonly Frame _key;
    private readonly Frame _pressedKey;
    private readonly Frame _quietKey;
    private readonly Frame _enterKey;
    private readonly Frame _shift;
    private readonly Frame _shiftOn;
    private readonly Frame _backspace;
    private readonly Frame _enter;
    private readonly List<KeyCap> _keys = [];

    private bool _signs;
    private bool _isShifted;

    /// <summary>The key the finger went down on and still holds, -1 for none.</summary>
    private int _held = -1;

    /// <summary>When the key held is typed next, for a key that repeats.</summary>
    private long _repeatAt;

    /// <summary>The key held was typed while it was held: its release types nothing more.</summary>
    private bool _repeated;

    /// <summary>Whether the next letter is a capital. It holds for one letter.</summary>
    public bool IsShifted
    {
        get => _isShifted;
        set
        {
            if (value != _isShifted)
            {
                _isShifted = value;
                MarkDirty();
            }
        }
    }

    public Keyboard(int x, int y, int width) : base(x, y, width, BoardHeight)
    {
        SetNormalFrame(ShellSkin.GetFrame("window.bar"));
        _key = ShellSkin.GetFrame("button.key.normal");
        _pressedKey = ShellSkin.GetFrame("button.key.pressed");
        _quietKey = ShellSkin.GetFrame("button.key.quiet");
        _enterKey = ShellSkin.GetFrame("button.normal");
        _shift = ShellSkin.GetFrame("button.key.shift");
        _shiftOn = ShellSkin.GetFrame("button.key.shift.on");
        _backspace = ShellSkin.GetFrame("button.key.backspace");
        _enter = ShellSkin.GetFrame("button.key.enter");
        LayKeys();
    }

    /// <summary>A tap is a press and a release on the same key, as on a button.</summary>
    public override void Update()
    {
        PointerManager pointer = Gui.Pointer;
        int key = KeyAt(pointer.X, pointer.Y);
        long now = Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

        if (pointer.IsLeftPressOn(this))
        {
            Hold(key);
            _repeated = false;
            _repeatAt = now + RepeatDelayMilliseconds;
        }
        else if (_held >= 0 && pointer.IsLeftButtonDown)
        {
            if (key == _held && _keys[_held].Kind == KeyKind.Backspace && now >= _repeatAt)
            {
                _repeated = true;
                _repeatAt = now + RepeatPeriodMilliseconds;
                Type(_keys[_held]);
            }
        }
        else if (_held >= 0)
        {
            int held = _held;
            Hold(-1);

            // A keyboard hidden while a key was held comes back with the button already up:
            // that one is not a tap.
            if (key == held && pointer.IsLeftButtonReleased && !_repeated)
            {
                Type(_keys[held]);
            }
        }
    }

    public override void Draw()
    {
        Clear(Color.Transparent);
        DrawFrame(Frame, 0, 0, Width, Height);

        int textY = (KeyHeight - Gui.Font.Height) / 2;
        for (int i = 0; i < _keys.Count; i++)
        {
            KeyCap key = _keys[i];
            DrawFrame(i == _held ? _pressedKey : RestingFrame(key.Kind), key.X, key.Y, key.Width, KeyHeight);

            switch (key.Kind)
            {
                case KeyKind.Character:
                    char character = _isShifted ? char.ToUpperInvariant(key.Character) : key.Character;
                    DrawChar(character, Gui.Font, Palette.Text.ToArgb(), key.X + ((key.Width - Gui.Font.Width) / 2), key.Y + textY);
                    break;
                case KeyKind.Page:
                    string name = _signs ? LettersName : SignsName;
                    DrawString(name, Gui.Font, Palette.Text, key.X + ((key.Width - Gui.Font.MeasureString(name)) / 2), key.Y + textY);
                    break;
                case KeyKind.Shift:
                    DrawFrame(_isShifted ? _shiftOn : _shift, key.X, key.Y, key.Width, KeyHeight);
                    break;
                case KeyKind.Backspace:
                    DrawFrame(_backspace, key.X, key.Y, key.Width, KeyHeight);
                    break;
                case KeyKind.Enter:
                    DrawFrame(_enter, key.X, key.Y, key.Width, KeyHeight);
                    break;
                default:
                    // The space bar says nothing.
                    break;
            }
        }
    }

    private Frame RestingFrame(KeyKind kind)
    {
        switch (kind)
        {
            case KeyKind.Character:
            case KeyKind.Space:
                return _key;
            case KeyKind.Enter:
                return _enterKey;
            default:
                return _quietKey;
        }
    }

    /// <summary>Does what a key does: types into the keys the controls read, or changes what the keyboard shows.</summary>
    private void Type(KeyCap key)
    {
        switch (key.Kind)
        {
            case KeyKind.Character:
                char character = _isShifted ? char.ToUpperInvariant(key.Character) : key.Character;
                Send(character, Key.NoName);
                IsShifted = false;
                break;
            case KeyKind.Space:
                Send(' ', Key.Spacebar);
                break;
            case KeyKind.Backspace:
                Send('\0', Key.Backspace);
                break;
            case KeyKind.Enter:
                Send('\0', Key.Enter);
                break;
            case KeyKind.Shift:
                IsShifted = !_isShifted;
                break;
            default:
                _signs = !_signs;
                _isShifted = false;
                LayKeys();
                break;
        }
    }

    private static void Send(char character, Key key)
    {
        KeyboardInput.Enqueue(new KeyEvent(character, key, false, false, false, KeyEvent.KeyEventType.Make));
    }

    /// <summary>
    /// Places the keys of the page shown. Three rows of characters, the third with Shift
    /// before it on the page of letters and Backspace after it, then the row that changes
    /// the page, with the space bar, a dot and Enter.
    /// </summary>
    private void LayKeys()
    {
        _keys.Clear();
        _held = -1;

        string[] rows = _signs ? s_signs : s_letters;
        int keyWidth = (Width - ((Columns + 1) * KeyGap)) / Columns;
        int stride = keyWidth + KeyGap;
        int left = (Width - (Columns * stride) + KeyGap) / 2;
        int right = left + (Columns * stride) - KeyGap;

        for (int row = 0; row < rows.Length; row++)
        {
            string characters = rows[row];
            int y = Padding + (row * (KeyHeight + KeyGap));
            bool last = row == rows.Length - 1;

            // The last row of characters is centered between Shift and Backspace when Shift is
            // there, and starts at the left when it is not.
            int width = (characters.Length * stride) - KeyGap;
            int start = last && _signs ? left : (Width - width) / 2;
            if (last && !_signs)
            {
                _keys.Add(new KeyCap(left, y, start - KeyGap - left, KeyKind.Shift, '\0'));
            }

            for (int i = 0; i < characters.Length; i++)
            {
                _keys.Add(new KeyCap(start + (i * stride), y, keyWidth, KeyKind.Character, characters[i]));
            }

            if (last)
            {
                int after = start + width + KeyGap;
                _keys.Add(new KeyCap(after, y, right - after, KeyKind.Backspace, '\0'));
            }
        }

        int bottom = Padding + ((Rows - 1) * (KeyHeight + KeyGap));
        int pageWidth = keyWidth * 3 / 2;
        int enterWidth = (keyWidth * 2) + KeyGap;
        int spaceWidth = right - left - pageWidth - keyWidth - enterWidth - (KeyGap * 3);
        _keys.Add(new KeyCap(left, bottom, pageWidth, KeyKind.Page, '\0'));
        _keys.Add(new KeyCap(left + pageWidth + KeyGap, bottom, spaceWidth, KeyKind.Space, ' '));
        _keys.Add(new KeyCap(right - enterWidth - KeyGap - keyWidth, bottom, keyWidth, KeyKind.Character, '.'));
        _keys.Add(new KeyCap(right - enterWidth, bottom, enterWidth, KeyKind.Enter, '\0'));
        MarkDirty();
    }

    private void Hold(int key)
    {
        if (key != _held)
        {
            _held = key;
            MarkDirty();
        }
    }

    /// <summary>The key under a point of the panel, -1 when the point is on none.</summary>
    private int KeyAt(int panelX, int panelY)
    {
        if (!IsInside(panelX, panelY))
        {
            return -1;
        }

        int x = panelX - AbsoluteX;
        int y = panelY - AbsoluteY;
        for (int i = 0; i < _keys.Count; i++)
        {
            KeyCap key = _keys[i];
            if (x >= key.X && x < key.X + key.Width && y >= key.Y && y < key.Y + KeyHeight)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>What a key does when it is typed.</summary>
    private enum KeyKind
    {
        /// <summary>Types its character, a capital while Shift holds.</summary>
        Character,
        Space,
        Shift,
        Backspace,
        Enter,

        /// <summary>Shows the keyboard's other page.</summary>
        Page
    }

    /// <summary>A key of the page shown: where it is on the keyboard, and what it does.</summary>
    private readonly struct KeyCap
    {
        public int X { get; }

        public int Y { get; }

        public int Width { get; }

        public KeyKind Kind { get; }

        /// <summary>What a Character key types. Nothing for another kind.</summary>
        public char Character { get; }

        public KeyCap(int x, int y, int width, KeyKind kind, char character)
        {
            X = x;
            Y = y;
            Width = width;
            Kind = kind;
            Character = character;
        }
    }
}
