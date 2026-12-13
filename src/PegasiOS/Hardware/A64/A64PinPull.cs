// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.A64;

/// <summary>The pull resistor inside the A64 on a pin: the two-bit value of its field in the port's pull registers.</summary>
internal enum A64PinPull
{
    /// <summary>No pull.</summary>
    None = 0,

    /// <summary>Pulled up.</summary>
    Up = 1,

    /// <summary>Pulled down.</summary>
    Down = 2
}
