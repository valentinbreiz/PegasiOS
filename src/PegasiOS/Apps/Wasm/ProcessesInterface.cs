// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics;
using PegasiOS.Processes;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>
/// The "processes" interface: the phone's processes as a task manager shows them, and the two
/// things it does to one. A process is named by its id. The times are in milliseconds and only
/// grow: a share of the CPU is how much a process's time grew between two reads, over how much
/// the clock did.
/// </summary>
internal static class ProcessesInterface
{
    public const string Name = "processes";

    /// <summary>In the flags of a process: it is an app, which has a screen and can be ended.</summary>
    private const int AppFlag = 1;

    /// <summary>In the flags of a process: it runs now. An app without it waits where it was.</summary>
    private const int RunningFlag = 2;

    /// <param name="table">The phone's processes.</param>
    /// <param name="clock">The time now in milliseconds, on the clock the processes are timed with.</param>
    /// <param name="threadCount">How many threads the kernel has.</param>
    public static WasmImports Create(ProcessTable table, Func<long> clock, Func<int> threadCount)
    {
        WasmImports imports = new(Name);

        // clock(): the time the times of the processes are compared with.
        imports.AddFunction("clock", 0, (memory, arguments) => (int)clock());

        // count(), then id(index) from 0: the processes, the shell first, then the apps in
        // the order they started. 0 past the last one.
        imports.AddFunction("count", 0, (memory, arguments) => table.Count);
        imports.AddFunction("id", 1, (memory, arguments) =>
        {
            int index = arguments[0];
            return index >= 0 && index < table.Count ? table[index].Id : 0;
        });

        // name(id, buffer, capacity): writes the name, returns its length in bytes. 0 for an
        // id no process has.
        imports.AddFunction("name", 3, (memory, arguments) =>
        {
            RunningProcess? process = table.Find(arguments[0]);
            return process is null ? 0 : WasmText.Write(memory, arguments[1], arguments[2], process.Name, "processes.name");
        });

        imports.AddFunction("flags", 1, (memory, arguments) =>
        {
            RunningProcess? process = table.Find(arguments[0]);
            if (process is null)
            {
                return 0;
            }

            return (process.IsApp ? AppFlag : 0) | (table.IsRunning(process) ? RunningFlag : 0);
        });

        // cpu_time(id): the time the kernel's loop spent in the process since it started.
        imports.AddFunction("cpu_time", 1, (memory, arguments) =>
        {
            RunningProcess? process = table.Find(arguments[0]);
            return process is null ? 0 : (int)(process.CpuTicks * 1000 / Stopwatch.Frequency);
        });

        // end(id) and switch_to(id): 0 when done, 1 for an id no process has, 2 for a process
        // that is part of the system. An app that ends itself goes once its function returns.
        imports.AddFunction("end", 1, (memory, arguments) => (int)table.End(arguments[0]));
        imports.AddFunction("switch_to", 1, (memory, arguments) => (int)table.Show(arguments[0]));

        imports.AddFunction("thread_count", 0, (memory, arguments) => threadCount());
        return imports;
    }
}
