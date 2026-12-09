// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.InteropServices;

namespace PegasiOS.Sdk;

/// <summary>
/// The phone's memory, as its page allocator and its collector count it: the "memory"
/// interface. An app has it when its package.xml asks, with &lt;Uses interface="memory" /&gt;.
/// </summary>
public static class Memory
{
    public static uint TotalPages => (uint)GetTotalPages();

    public static uint FreePages => (uint)GetFreePages();

    /// <summary>The size of a page, in bytes.</summary>
    public static uint PageSize => (uint)GetPageSize();

    /// <summary>The garbage collections so far.</summary>
    public static uint Collections => (uint)GetCollections();

    [WasmImportLinkage]
    [DllImport("memory", EntryPoint = "total_pages")]
    private static extern int GetTotalPages();

    [WasmImportLinkage]
    [DllImport("memory", EntryPoint = "free_pages")]
    private static extern int GetFreePages();

    [WasmImportLinkage]
    [DllImport("memory", EntryPoint = "page_size")]
    private static extern int GetPageSize();

    [WasmImportLinkage]
    [DllImport("memory", EntryPoint = "collections")]
    private static extern int GetCollections();
}
