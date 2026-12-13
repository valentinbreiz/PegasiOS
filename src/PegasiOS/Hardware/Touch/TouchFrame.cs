// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;

namespace PegasiOS.Hardware.Touch;

/// <summary>
/// The fingers of one report of the touch controller. One frame is filled again by every
/// report, so reading the panel allocates nothing.
/// </summary>
internal sealed class TouchFrame
{
    /// <summary>The most fingers a report holds: ten on the Goodix GT9 controllers.</summary>
    public const int Capacity = 10;

    private readonly TouchContact[] _contacts = new TouchContact[Capacity];

    /// <summary>How many fingers are on the panel: 0 once the last one is lifted.</summary>
    public int Count { get; private set; }

    /// <summary>Finger <paramref name="index"/> of the report, in the controller's order.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not below <see cref="Count"/>.</exception>
    public TouchContact this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return _contacts[index];
        }
    }

    /// <summary>Empties the frame for a report of <paramref name="count"/> fingers, which <see cref="Set"/> then fills.</summary>
    internal void Reset(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Capacity);
        Count = count;
    }

    internal void Set(int index, TouchContact contact)
    {
        _contacts[index] = contact;
    }
}
