// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Runtime.CompilerServices;

namespace PegasiOS.Sdk;

/// <summary>
/// Writes a text into a buffer the app gives, in UTF-8: what does not fit is dropped. An app
/// has no heap, so no string: it writes a text where it has room (a "stackalloc", or a static
/// struct marked <see cref="InlineArrayAttribute" />) and gives <see cref="Text" /> to the system.
/// </summary>
public unsafe ref struct TextBuilder
{
    /// <summary>The digits of the largest number <see cref="Append(uint)" /> takes.</summary>
    private const int MaxDigits = 10;

    private readonly Span<byte> _buffer;
    private int _length;

    /// <summary>What was written so far.</summary>
    public readonly ReadOnlySpan<byte> Text => new(ref _buffer._reference, _length);

    public TextBuilder(Span<byte> buffer)
    {
        _buffer = buffer;
        _length = 0;
    }

    public void Append(ReadOnlySpan<byte> text)
    {
        int count = text.Length;
        int room = _buffer.Length - _length;
        if (count > room)
        {
            count = room;
        }

        SpanHelpers.Memmove(ref Unsafe.Add(ref _buffer._reference, _length), ref text._reference, (nuint)count);
        _length += count;
    }

    /// <summary>A number, in decimal.</summary>
    public void Append(uint value)
    {
        int count = 1;
        for (uint rest = value; rest >= 10; rest /= 10)
        {
            count++;
        }

        if (count > _buffer.Length - _length)
        {
            AppendStart(value, count);
            return;
        }

        // In place, from the last digit: they come out in that order.
        byte* at = (byte*)Unsafe.AsPointer(ref _buffer._reference) + _length + count;
        do
        {
            *--at = (byte)('0' + value % 10);
            value /= 10;
        }
        while (value != 0);

        _length += count;
    }

    /// <summary>The digits of a number that fit in what is left of the buffer: its first ones.</summary>
    private void AppendStart(uint value, int count)
    {
        byte* digits = stackalloc byte[MaxDigits];
        for (int i = count - 1; i >= 0; i--)
        {
            digits[i] = (byte)('0' + value % 10);
            value /= 10;
        }

        Append(new ReadOnlySpan<byte>(digits, count));
    }

    /// <summary>Starts over, in the same buffer.</summary>
    public void Clear()
    {
        _length = 0;
    }
}
