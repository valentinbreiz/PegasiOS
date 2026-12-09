// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime;
using System.Runtime.InteropServices;

namespace Internal.Runtime.CompilerHelpers;

/// <summary>
/// The other functions compiled code expects from a runtime. The ones that find a call's
/// stack are in runtime.c, as they run before C# code has one.
/// </summary>
internal static class AppRuntime
{
    /// <summary>Stops the app: the module traps, and the system shows it stopped.</summary>
    [DllImport("*", EntryPoint = "app_trap")]
    public static extern void Trap();

    // Called where an exception would be caught, or would leave the module. Nothing throws.

    [RuntimeExport("RhpHandleExceptionWasmCatch")]
    private static object? RhpHandleExceptionWasmCatch(nuint catchUnwindIndex)
    {
        Trap();
        return null;
    }

    [RuntimeExport("RhpHandleUnhandledException")]
    private static void RhpHandleUnhandledException(object exception)
    {
        Trap();
    }
}
