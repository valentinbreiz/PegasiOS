// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.InteropServices;

/// <summary>
/// Marks a function that lives outside the module. With <see cref="WasmImportLinkageAttribute" />,
/// it is one the module imports: the name given here is the interface, EntryPoint the function.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DllImportAttribute : Attribute
{
    public string? EntryPoint;

    public string Value { get; }

    public DllImportAttribute(string dllName)
    {
        Value = dllName;
    }
}
