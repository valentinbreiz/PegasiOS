// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;
using Internal.Runtime.CompilerHelpers;

namespace System;

/// <summary>
/// A <see cref="Span{T}" /> that is only read. A "..."u8 literal is one, of bytes: the text
/// in UTF-8, which is how a text goes to the system.
/// </summary>
public readonly ref struct ReadOnlySpan<T>
{
    internal readonly ref T _reference;
    internal readonly int _length;

    /// <summary>How many values it holds.</summary>
    public int Length => _length;

    public bool IsEmpty => _length == 0;

    /// <summary>The value at an index, from 0. An index outside the span stops the app.</summary>
    public ref readonly T this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if ((uint)index >= (uint)_length)
            {
                ThrowHelpers.ThrowIndexOutOfRangeException();
            }

            return ref Unsafe.Add(ref _reference, index);
        }
    }

    /// <summary>The span of a "..."u8 literal: the compiler calls it over the literal's bytes.</summary>
    public unsafe ReadOnlySpan(void* pointer, int length)
    {
        if (length < 0)
        {
            ThrowHelpers.ThrowArgumentOutOfRangeException();
        }

        _reference = ref Unsafe.AsRef<T>(pointer);
        _length = length;
    }

    /// <summary>
    /// The C# compiler wants this one to exist before it accepts a "..."u8 literal, and then
    /// calls the one above. An app has no heap to make an array in: nothing reaches it.
    /// </summary>
    public ReadOnlySpan(T[]? array, int start, int length)
    {
        ThrowHelpers.ThrowArgumentException();
        _reference = ref Unsafe.NullRef<T>();
        _length = 0;
    }

    internal ReadOnlySpan(ref T reference, int length)
    {
        _reference = ref reference;
        _length = length;
    }

    /// <summary>The part from an index to the end.</summary>
    public ReadOnlySpan<T> Slice(int start)
    {
        if ((uint)start > (uint)_length)
        {
            ThrowHelpers.ThrowArgumentOutOfRangeException();
        }

        return new ReadOnlySpan<T>(ref Unsafe.Add(ref _reference, start), _length - start);
    }

    /// <summary>A part of that many values, from an index.</summary>
    public ReadOnlySpan<T> Slice(int start, int length)
    {
        if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start))
        {
            ThrowHelpers.ThrowArgumentOutOfRangeException();
        }

        return new ReadOnlySpan<T>(ref Unsafe.Add(ref _reference, start), length);
    }

    /// <summary>Copies the values into another span, from its start. One too short for them stops the app.</summary>
    public void CopyTo(Span<T> destination)
    {
        if ((uint)_length > (uint)destination._length)
        {
            ThrowHelpers.ThrowArgumentException();
        }

        SpanHelpers.Memmove(
            ref Unsafe.As<T, byte>(ref destination._reference),
            ref Unsafe.As<T, byte>(ref _reference),
            (nuint)_length * (nuint)Unsafe.SizeOf<T>());
    }

    /// <summary>What a "fixed" statement takes the address of.</summary>
    public ref readonly T GetPinnableReference()
    {
        return ref _reference;
    }
}
