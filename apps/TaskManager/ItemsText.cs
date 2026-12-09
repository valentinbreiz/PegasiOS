// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;

namespace TaskManager;

/// <summary>
/// The bytes the list's text is written into. A static field and not a "stackalloc", which is
/// cleared each time: this one is written once a second.
/// </summary>
[InlineArray(Program.MaxProcesses * Program.RowCapacity)]
internal struct ItemsText
{
    private byte _first;
}
