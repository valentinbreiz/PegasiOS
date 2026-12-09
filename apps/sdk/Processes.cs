// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Runtime.InteropServices;

namespace PegasiOS.Sdk;

/// <summary>
/// What the phone runs: the "processes" interface. An app has it when its package.xml asks,
/// with &lt;Uses interface="processes" /&gt;.
/// <para>
/// The processes are the shell and each app whose code is loaded. All run on the system's one
/// loop, which counts the time it spends in each. The times are in milliseconds and only
/// grow: a share of the CPU is how much a process's time grew between two reads, over how
/// much <see cref="Clock" /> did.
/// </para>
/// </summary>
public static unsafe class Processes
{
    /// <summary>The clock the times are measured on, in milliseconds.</summary>
    public static uint Clock => (uint)GetClock();

    public static int Count => GetCount();

    /// <summary>How many threads the kernel has.</summary>
    public static int ThreadCount => GetThreadCount();

    /// <summary>The id of a process by its place in the list, from 0; 0 past the last one.</summary>
    public static int IdAt(int index)
    {
        return GetId(index);
    }

    /// <summary>Writes the name of a process into a buffer, and returns its length in bytes.</summary>
    public static int ReadName(int id, Span<byte> buffer)
    {
        fixed (byte* pointer = buffer)
        {
            return GetName(id, pointer, buffer.Length);
        }
    }

    public static ProcessFlags FlagsOf(int id)
    {
        return (ProcessFlags)GetFlags(id);
    }

    /// <summary>The time the system spent in a process, in milliseconds.</summary>
    public static uint CpuTimeOf(int id)
    {
        return (uint)GetCpuTime(id);
    }

    /// <summary>Ends an app. An app that ends itself goes once its function has returned.</summary>
    public static ProcessRequestResult End(int id)
    {
        return (ProcessRequestResult)RequestEnd(id);
    }

    /// <summary>Shows an app's screen.</summary>
    public static ProcessRequestResult SwitchTo(int id)
    {
        return (ProcessRequestResult)RequestSwitchTo(id);
    }

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "clock")]
    private static extern int GetClock();

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "count")]
    private static extern int GetCount();

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "thread_count")]
    private static extern int GetThreadCount();

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "id")]
    private static extern int GetId(int index);

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "name")]
    private static extern int GetName(int id, byte* buffer, int capacity);

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "flags")]
    private static extern int GetFlags(int id);

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "cpu_time")]
    private static extern int GetCpuTime(int id);

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "end")]
    private static extern int RequestEnd(int id);

    [WasmImportLinkage]
    [DllImport("processes", EntryPoint = "switch_to")]
    private static extern int RequestSwitchTo(int id);
}
