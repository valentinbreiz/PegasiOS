// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Sdk;

/// <summary>
/// The phone as a whole, its clock and what the system found of the machine when it started:
/// the "system" interface. An app has it when its package.xml asks, with
/// &lt;Uses interface="system" /&gt;; without it, the app is not loaded.
/// </summary>
public static class Phone
{
    /// <summary>Milliseconds since the phone started.</summary>
    public static uint Uptime => SystemImports.Uptime();

    /// <summary>
    /// The panel the phone draws on: its size in pixels, and the display that drives it, with
    /// an empty name when the system found none.
    /// </summary>
    public static PanelInfo Panel => SystemImports.Panel();

    /// <summary>How many cores of the processor are online.</summary>
    public static int Cores => (int)SystemImports.Cores();

    /// <summary>The machine's memory, in megabytes.</summary>
    public static int Ram => (int)SystemImports.Ram();

    /// <summary>
    /// The phone's storage: the first disk the system found and its size in megabytes, with
    /// an empty name when it found none.
    /// </summary>
    public static DiskInfo Disk => SystemImports.Disk();

    /// <summary>What stands for the finger, as its driver names it. Empty when the system found none.</summary>
    public static string Pointer => SystemImports.Pointer();

    /// <summary>The kernel the phone runs on, with its version.</summary>
    public static string Kernel => SystemImports.Kernel();
}
