// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.A64;

/// <summary>A port of the A64's pin controller (PIO, at 0x01C20800), by its index there: the A64 has no port A.</summary>
internal enum A64Port
{
    /// <summary>Port B.</summary>
    B = 1,

    /// <summary>Port C.</summary>
    C = 2,

    /// <summary>Port D.</summary>
    D = 3,

    /// <summary>Port E.</summary>
    E = 4,

    /// <summary>Port F.</summary>
    F = 5,

    /// <summary>Port G.</summary>
    G = 6,

    /// <summary>Port H: on the PinePhone, TWI0 and the touch panel's two lines.</summary>
    H = 7
}
