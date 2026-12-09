// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.InteropServices;

/// <summary>Makes a <see cref="DllImportAttribute" /> function an import of the WebAssembly module.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class WasmImportLinkageAttribute : Attribute
{
}
