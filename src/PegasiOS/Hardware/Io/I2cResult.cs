// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.Io;

/// <summary>How an I2C transfer ended.</summary>
internal enum I2cResult
{
    /// <summary>Every byte went through.</summary>
    Done,

    /// <summary>No device acknowledged the address: nothing is there, or it has no power.</summary>
    AddressNotAcknowledged,

    /// <summary>The device refused a byte sent to it.</summary>
    DataNotAcknowledged,

    /// <summary>Another master took the bus.</summary>
    ArbitrationLost,

    /// <summary>The controller entered a state the transfer does not expect.</summary>
    UnexpectedStatus,

    /// <summary>The controller did not finish a step in time: a device stretching the clock, or no clock to the controller.</summary>
    Timeout,

    /// <summary>SCL or SDA reads low with no transfer running: the pull-ups have no power, or a device holds the bus.</summary>
    BusHeldLow
}
