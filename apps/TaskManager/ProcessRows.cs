// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;

namespace TaskManager;

/// <summary>The rows of the list.</summary>
[InlineArray(Program.MaxProcesses)]
internal struct ProcessRows
{
    private ProcessRow _first;
}
