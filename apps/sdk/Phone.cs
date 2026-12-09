// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.InteropServices;

namespace PegasiOS.Sdk;

/// <summary>
/// The phone as a whole: the "system" interface. An app has it when its package.xml asks,
/// with &lt;Uses interface="system" /&gt;; without it, the app is not loaded.
/// </summary>
public static class Phone
{
    /// <summary>Milliseconds since the phone started.</summary>
    public static uint Uptime => (uint)GetUptime();

    [WasmImportLinkage]
    [DllImport("system", EntryPoint = "uptime")]
    private static extern int GetUptime();
}
