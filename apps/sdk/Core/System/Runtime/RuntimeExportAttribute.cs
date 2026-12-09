// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime;

/// <summary>Gives a method of this library the name compiled code calls it by.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RuntimeExportAttribute : Attribute
{
    public RuntimeExportAttribute(string entry)
    {
    }
}
