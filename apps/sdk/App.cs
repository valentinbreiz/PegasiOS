// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Runtime.InteropServices;

namespace PegasiOS.Sdk;

/// <summary>
/// The app itself: the elements of its screen, its timers and its lines in the log. Every
/// app has it; it is the "app" interface of the system.
/// <para>
/// An app's code draws nothing and never runs on its own. The system draws the app's layout
/// file, then calls the functions the code exports (see <see cref="UnmanagedCallersOnlyAttribute" />).
/// Each should return soon: the phone waits for it.
/// </para>
/// <para>
/// A text is a span of bytes in UTF-8, which is what a "..."u8 literal is. A call the system
/// cannot make sense of (an id the layout does not have, a property an element does not have)
/// stops the app, with the reason on its screen and in the log.
/// </para>
/// </summary>
public static unsafe class App
{
    /// <summary>The element with that id in the layout. An id the layout does not have stops the app.</summary>
    public static Element Find(ReadOnlySpan<byte> id)
    {
        fixed (byte* pointer = id)
        {
            return new Element(Find(pointer, id.Length));
        }
    }

    /// <summary>
    /// Runs the function the app exports under that name every that many milliseconds, the
    /// first time one period from now, while the app is on the screen.
    /// </summary>
    public static void Every(int milliseconds, ReadOnlySpan<byte> function)
    {
        fixed (byte* pointer = function)
        {
            Every(milliseconds, pointer, function.Length);
        }
    }

    /// <summary>Writes a line to the system's log, after the app's name.</summary>
    public static void Log(ReadOnlySpan<byte> text)
    {
        fixed (byte* pointer = text)
        {
            Log(pointer, text.Length);
        }
    }

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "find")]
    private static extern int Find(byte* id, int length);

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "every")]
    private static extern void Every(int milliseconds, byte* function, int length);

    [WasmImportLinkage]
    [DllImport("app", EntryPoint = "log")]
    private static extern void Log(byte* text, int length);
}
