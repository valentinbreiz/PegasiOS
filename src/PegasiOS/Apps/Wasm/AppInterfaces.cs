// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Diagnostics;
using System.IO;
using Cosmos.Kernel.System.Diagnostics;
using PegasiOS.Processes;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>
/// The interfaces of the system a package can ask for in its manifest, by name. They are all
/// an app can do outside its own screen: a module that imports a function from an interface
/// its package does not name is not loaded.
/// </summary>
internal static class AppInterfaces
{
    /// <summary>The imports of an interface, for one app.</summary>
    /// <param name="name">The interface's name, as a manifest gives it.</param>
    /// <param name="processes">The phone's processes.</param>
    /// <param name="writer">Writes what a function returns into the app's memory.</param>
    /// <exception cref="InvalidDataException">The system has no interface of that name.</exception>
    public static WasmImports Create(string name, ProcessTable processes, AppWriter writer)
    {
        switch (name)
        {
            case SystemInterface.Name:
                return SystemInterface.Create();
            case MemoryInterface.Name:
                return MemoryInterface.Create();
            case ProcessesInterface.Name:
                return ProcessesInterface.Create(processes, Clock, CountThreads, writer);
            default:
                throw new InvalidDataException($"The system has no interface named '{name}'.");
        }
    }

    /// <summary>The clock the processes are timed with, in milliseconds.</summary>
    private static long Clock()
    {
        return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;
    }

    private static int CountThreads()
    {
        return SchedulerDiagnostics.ThreadCount;
    }
}
