// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;

namespace TaskManager;

/// <summary>The last sample, a process each.</summary>
[InlineArray(Program.MaxProcesses)]
internal struct ProcessSamples
{
    private ProcessSample _first;
}
