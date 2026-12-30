// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.Touch;

/// <summary>One finger on the panel, as the touch controller reported it.</summary>
internal readonly struct TouchContact
{
    /// <summary>The number the controller keeps for this finger while it stays on the panel.</summary>
    public byte Id { get; }

    /// <summary>The horizontal position, in the controller's resolution.</summary>
    public int X { get; }

    /// <summary>The vertical position, in the controller's resolution.</summary>
    public int Y { get; }

    /// <summary>The size of the touch, in the controller's units.</summary>
    public int Size { get; }

    /// <summary>A contact of finger <paramref name="id"/> at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public TouchContact(byte id, int x, int y, int size)
    {
        Id = id;
        X = x;
        Y = y;
        Size = size;
    }
}
