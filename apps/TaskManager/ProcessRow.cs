// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics.CodeAnalysis;
using PegasiOS.Sdk;

namespace TaskManager;

/// <summary>A process as the list shows it.</summary>
internal struct ProcessRow
{
    private ProcessName _name;
    private int _nameLength;

    public int Id { get; private set; }

    public ProcessFlags Flags { get; private set; }

    /// <summary>The time the system spent in it, in milliseconds.</summary>
    public uint CpuTime { get; private set; }

    /// <summary>Its share of the CPU, in thousandths; -1 until it was sampled twice.</summary>
    public int Share { get; set; }

    public readonly bool IsApp => (Flags & ProcessFlags.App) != 0;

    public readonly bool IsRunning => (Flags & ProcessFlags.Running) != 0;

    [UnscopedRef]
    public readonly ReadOnlySpan<byte> Name => ((ReadOnlySpan<byte>)_name).Slice(0, _nameLength);

    /// <summary>Reads a process from the system.</summary>
    public void Read(int id, ProcessFlags flags)
    {
        Id = id;
        Flags = flags;
        CpuTime = Processes.CpuTimeOf(id);
        _nameLength = Processes.ReadName(id, _name);
    }
}
