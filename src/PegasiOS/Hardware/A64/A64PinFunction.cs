// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.A64;

/// <summary>
/// What a pin of the A64 does: the three-bit value of its field in the port's configure
/// registers. Functions 2 to 5 are the peripherals the manual lists for that pin.
/// </summary>
internal enum A64PinFunction
{
    /// <summary>A plain input.</summary>
    Input = 0,

    /// <summary>A plain output, at the level of the pin's bit in the data register.</summary>
    Output = 1,

    /// <summary>The pin's first peripheral: TWI0's SCK on PH0 and its SDA on PH1.</summary>
    Function2 = 2,

    /// <summary>The pin's second peripheral.</summary>
    Function3 = 3,

    /// <summary>The pin's third peripheral.</summary>
    Function4 = 4,

    /// <summary>The pin's fourth peripheral.</summary>
    Function5 = 5,

    /// <summary>An external interrupt input of the port.</summary>
    Interrupt = 6,

    /// <summary>Not connected inside the chip: the state of a pin out of reset.</summary>
    Disabled = 7
}
