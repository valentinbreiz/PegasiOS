// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.Io;

/// <summary>Waits a driver makes between two steps a chip times, such as a reset pulse.</summary>
internal interface IDelay
{
    /// <summary>Returns after at least <paramref name="milliseconds"/>.</summary>
    /// <param name="milliseconds">The time to wait.</param>
    void Sleep(uint milliseconds);
}
