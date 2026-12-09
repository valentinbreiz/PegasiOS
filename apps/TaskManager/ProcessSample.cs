// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace TaskManager;

/// <summary>What a process had when the shares were last measured.</summary>
internal struct ProcessSample
{
    public int Id { get; set; }

    public uint CpuTime { get; set; }

    public int Share { get; set; }
}
