// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;

namespace TaskManager;

/// <summary>The bytes a process's name is read into.</summary>
[InlineArray(Capacity)]
internal struct ProcessName
{
    public const int Capacity = 32;

    private byte _first;
}
