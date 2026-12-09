// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Text;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>
/// Text across the border between an app's module and the kernel. A module knows numbers
/// only: a text is an address in the module's memory and a length in bytes, in UTF-8. The
/// kernel checks both against the memory before it reads or writes a byte.
/// </summary>
internal static class WasmText
{
    /// <summary>Reads a text the module passes.</summary>
    /// <param name="function">The function the module called, for the message.</param>
    /// <exception cref="WasmException">The text is not inside the module's memory.</exception>
    public static string Read(ReadOnlySpan<byte> memory, int address, int length, string function)
    {
        if (address < 0 || length < 0 || (long)address + length > memory.Length)
        {
            throw new WasmException($"{function}: a text of {length} bytes at {address} is outside the app's memory.");
        }

        return Encoding.UTF8.GetString(memory.Slice(address, length));
    }

    /// <summary>
    /// Writes a text into a buffer of the module, cut between two characters when the buffer
    /// is too small for it.
    /// </summary>
    /// <param name="function">The function the module called, for the message.</param>
    /// <returns>How many bytes were written.</returns>
    /// <exception cref="WasmException">The buffer is not inside the module's memory.</exception>
    public static int Write(Span<byte> memory, int address, int capacity, string text, string function)
    {
        if (address < 0 || capacity < 0 || (long)address + capacity > memory.Length)
        {
            throw new WasmException($"{function}: a buffer of {capacity} bytes at {address} is outside the app's memory.");
        }

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int length = Math.Min(bytes.Length, capacity);

        // A byte that continues a character is 10xxxxxx: step back to the start of the one cut.
        while (length > 0 && length < bytes.Length && (bytes[length] & 0xC0) == 0x80)
        {
            length--;
        }

        bytes.AsSpan(0, length).CopyTo(memory.Slice(address, length));
        return length;
    }
}
