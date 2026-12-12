// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using PegasiOS.Apps.Abi;
using PegasiOS.Hardware;
using PegasiOS.Wasm;

namespace PegasiOS.Apps.Interfaces;

/// <summary>
/// The "system" interface: what any app may know of the phone it runs on. Its clock, and what
/// the kernel found of the machine when it started.
/// </summary>
internal static class SystemInterface
{
    public const string Name = "system";

    // A panel as the world's record lays it in the app's memory: width, height, display (an
    // address and a length).
    private const int PanelWidthOffset = 0;
    private const int PanelHeightOffset = 4;
    private const int PanelDisplayOffset = 8;

    // A disk: name (an address and a length), megabytes.
    private const int DiskNameOffset = 0;
    private const int DiskMegabytesOffset = 8;

    /// <param name="facts">What the kernel found of the machine.</param>
    /// <param name="uptime">Milliseconds since the kernel started.</param>
    /// <param name="writer">Writes what a function returns into the app's memory.</param>
    public static WasmImports Create(PhoneFacts facts, Func<long> uptime, AppWriter writer)
    {
        WasmImports imports = new(AppAbi.Interface(Name));

        // uptime(): milliseconds since the kernel started. It wraps after 49 days.
        imports.AddFunction("uptime", 0, (memory, arguments) => (int)uptime());

        // panel(result) and disk(result): the record is written at "result".
        imports.AddAction("panel", 1, (memory, arguments) => WritePanel(facts, writer, arguments[0]));
        imports.AddAction("disk", 1, (memory, arguments) => WriteDisk(facts, writer, arguments[0]));

        imports.AddFunction("cores", 0, (memory, arguments) => facts.Cores);
        imports.AddFunction("ram", 0, (memory, arguments) => facts.RamMegabytes);

        // pointer(result) and kernel(result): the text's address and its length are written
        // at "result".
        imports.AddAction("pointer", 1, (memory, arguments) => WriteText(writer, arguments[0], facts.Pointer, "system.pointer"));
        imports.AddAction("kernel", 1, (memory, arguments) => WriteText(writer, arguments[0], facts.Kernel, "system.kernel"));
        return imports;
    }

    private static int WritePanel(PhoneFacts facts, AppWriter writer, int result)
    {
        const string Function = "system.panel";

        writer.WriteInt32(result + PanelWidthOffset, facts.PanelWidth, Function);
        writer.WriteInt32(result + PanelHeightOffset, facts.PanelHeight, Function);
        writer.WriteText(result + PanelDisplayOffset, facts.Display, Function);
        return 0;
    }

    private static int WriteDisk(PhoneFacts facts, AppWriter writer, int result)
    {
        const string Function = "system.disk";

        writer.WriteText(result + DiskNameOffset, facts.Disk, Function);
        writer.WriteInt32(result + DiskMegabytesOffset, facts.DiskMegabytes, Function);
        return 0;
    }

    private static int WriteText(AppWriter writer, int result, string text, string function)
    {
        writer.WriteText(result, text, function);
        return 0;
    }
}
