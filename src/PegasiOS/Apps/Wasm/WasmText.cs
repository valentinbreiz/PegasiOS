// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Buffers.Binary;
using System.Text;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>
/// Text an app passes the kernel. A module knows numbers only: a text is an address in the
/// module's memory and a length in bytes, in UTF-8, and a list of texts is the address of
/// that many such pairs. The kernel checks every one against the memory before it reads a
/// byte, and reads no more than a screen or a line of the log has a use for: what it reads it
/// copies into its own memory.
/// </summary>
internal static class WasmText
{
    /// <summary>The longest text the kernel reads from an app, in bytes.</summary>
    public const int MaxLength = 4096;

    /// <summary>The most texts a list an app passes may have.</summary>
    public const int MaxItems = 1024;

    /// <summary>The size of a text in a list: its address, then its length.</summary>
    private const int ItemSize = 2 * sizeof(int);

    /// <summary>Reads a text the module passes.</summary>
    /// <param name="function">The function the module called, for the message.</param>
    /// <exception cref="WasmException">The text is not inside the module's memory, or is too long.</exception>
    public static string Read(ReadOnlySpan<byte> memory, int address, int length, string function)
    {
        if (address < 0 || length < 0 || (long)address + length > memory.Length)
        {
            throw new WasmException($"{function}: a text of {length} bytes at {address} is outside the app's memory.");
        }

        if (length > MaxLength)
        {
            throw new WasmException($"{function}: a text of {length} bytes, and the system reads {MaxLength} at most.");
        }

        return Encoding.UTF8.GetString(memory.Slice(address, length));
    }

    /// <summary>Reads a list of texts the module passes.</summary>
    /// <param name="address">The address of the list: for each text, its address then its length.</param>
    /// <param name="count">How many texts the list has.</param>
    /// <param name="function">The function the module called, for the message.</param>
    /// <exception cref="WasmException">The list or one of its texts is not inside the module's memory, or is too long.</exception>
    public static string[] ReadList(ReadOnlySpan<byte> memory, int address, int count, string function)
    {
        if (count < 0 || count > MaxItems)
        {
            throw new WasmException($"{function}: a list of {count} texts, and the system reads {MaxItems} at most.");
        }

        if (address < 0 || (long)address + (long)count * ItemSize > memory.Length)
        {
            throw new WasmException($"{function}: a list of {count} texts at {address} is outside the app's memory.");
        }

        string[] texts = new string[count];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> item = memory.Slice(address + i * ItemSize, ItemSize);
            texts[i] = Read(memory, BinaryPrimitives.ReadInt32LittleEndian(item), BinaryPrimitives.ReadInt32LittleEndian(item[sizeof(int)..]), function);
        }

        return texts;
    }
}
