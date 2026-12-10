// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Wasm;

/// <summary>The "system" interface: what any app may know of the phone it runs on.</summary>
internal static class SystemInterface
{
    public const string Name = "system";

    public static WasmImports Create()
    {
        WasmImports imports = new(AppAbi.Interface(Name));

        // uptime(): milliseconds since the kernel started. It wraps after 49 days.
        imports.AddFunction("uptime", 0, (memory, arguments) => (int)Environment.TickCount64);
        return imports;
    }
}
