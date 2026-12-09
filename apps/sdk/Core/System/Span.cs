// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;
using Internal.Runtime.CompilerHelpers;

namespace System;

/// <summary>
/// A run of values somewhere in the app's memory, which knows its length: an index past its
/// end stops the app instead of reading or writing what lies after it. It stands in for an
/// array, which an app has no heap to make: a "stackalloc" gives one, and so does a struct
/// marked <see cref="InlineArrayAttribute" />.
/// </summary>
public readonly ref struct Span<T>
{
    internal readonly ref T _reference;
    internal readonly int _length;

    /// <summary>How many values it holds.</summary>
    public int Length => _length;

    public bool IsEmpty => _length == 0;

    /// <summary>The value at an index, from 0. An index outside the span stops the app.</summary>
    public ref T this[int index]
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

    /// <summary>The span a "stackalloc" makes.</summary>
    public unsafe Span(void* pointer, int length)
    {
        if (length < 0)
        {
            ThrowHelpers.ThrowArgumentOutOfRangeException();
        }

        _reference = ref Unsafe.AsRef<T>(pointer);
        _length = length;
    }

    internal Span(ref T reference, int length)
    {
        _reference = ref reference;
        _length = length;
    }

    public static implicit operator ReadOnlySpan<T>(Span<T> span)
    {
        return new ReadOnlySpan<T>(ref span._reference, span._length);
    }

    /// <summary>The part from an index to the end.</summary>
    public Span<T> Slice(int start)
    {
        if ((uint)start > (uint)_length)
        {
            ThrowHelpers.ThrowArgumentOutOfRangeException();
        }

        return new Span<T>(ref Unsafe.Add(ref _reference, start), _length - start);
    }

    /// <summary>A part of that many values, from an index.</summary>
    public Span<T> Slice(int start, int length)
    {
        if ((uint)start > (uint)_length || (uint)length > (uint)(_length - start))
        {
            ThrowHelpers.ThrowArgumentOutOfRangeException();
        }

        return new Span<T>(ref Unsafe.Add(ref _reference, start), length);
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
    public ref T GetPinnableReference()
    {
        return ref _reference;
    }
}
