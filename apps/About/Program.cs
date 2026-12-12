// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Sdk;

namespace About;

/// <summary>
/// About: what the kernel found of the machine it runs on, one row per fact. The screen is
/// About.xml; this class fills its rows, once. Every value comes from the system, which read
/// it when it started: none is copied from the PinePhone's data sheet, so the screen tells a
/// wrong virtual machine from a right one.
/// </summary>
internal static class Program
{
    private const uint MegabytesPerGigabyte = 1024;

    /// <summary>What a row says of a part the system did not find.</summary>
    private const string None = "none";

    /// <summary>What the system calls once, when the app is loaded.</summary>
    public static void Start()
    {
        PanelInfo panel = Phone.Panel;
        string size = $"{panel.Width}x{panel.Height}";
        App.Find("display").SetText(panel.Display.Length == 0 ? size : $"{size} {panel.Display}");

        int cores = Phone.Cores;
        App.Find("cpu").SetText(cores == 1 ? "1 core online" : $"{cores} cores online");
        App.Find("memory").SetText($"{Phone.Ram} MB");

        DiskInfo disk = Phone.Disk;
        App.Find("storage").SetText(disk.Name.Length == 0 ? None : $"{disk.Name} {disk.Megabytes / MegabytesPerGigabyte} GB");

        string pointer = Phone.Pointer;
        App.Find("touch").SetText(pointer.Length == 0 ? None : pointer);
        App.Find("kernel").SetText(Phone.Kernel);
    }
}
