// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Runtime.InteropServices;
using PegasiOS.Sdk;

namespace TaskManager;

/// <summary>
/// Task Manager: the phone's processes and their share of the CPU, its memory and its up
/// time. It ends an app, or shows one. The screen is TaskManager.xml; this class fills it,
/// once a second, and answers its buttons.
/// <para>
/// The system gives times that only grow: a share of the CPU is how much a process's time
/// grew since the previous sample, over how much the clock did.
/// </para>
/// </summary>
internal static class Program
{
    public const int MaxProcesses = 16;

    private const int RefreshMilliseconds = 1000;

    /// <summary>Shares are measured over this long at least: over less, one call weighs too much.</summary>
    private const uint ShortestSampleMilliseconds = 250;

    /// <summary>The longest line of the card, of the status and of the log, in bytes.</summary>
    private const int LineCapacity = 160;

    /// <summary>The room a row of the list has, in bytes.</summary>
    public const int RowCapacity = 96;

    // The elements of the layout.
    private static Element s_cpu;
    private static Element s_memory;
    private static Element s_uptime;
    private static Element s_threads;
    private static Element s_collections;
    private static Element s_list;
    private static Element s_status;

    /// <summary>The rows of the list, in their order: the apps, then the system's processes.</summary>
    private static ProcessRows s_rows;
    private static int s_rowCount;

    /// <summary>The last sample the shares were measured at: each process's time and share then.</summary>
    private static ProcessSamples s_samples;
    private static int s_sampleCount;
    private static uint s_sampleClock;

    /// <summary>How many processes the log was last told of.</summary>
    private static int s_loggedCount;

    private static ItemsText s_itemsText;

    // --- what the system calls ----------------------------------------------------------

    [UnmanagedCallersOnly(EntryPoint = "start")]
    public static void Start()
    {
        s_cpu = App.Find("cpu"u8);
        s_memory = App.Find("memory"u8);
        s_uptime = App.Find("uptime"u8);
        s_threads = App.Find("threads"u8);
        s_collections = App.Find("collections"u8);
        s_list = App.Find("processes"u8);
        s_status = App.Find("status"u8);

        s_status.SetText("Tap a process to select it."u8);
        Refresh();
        App.Every(RefreshMilliseconds, "refresh"u8);
    }

    [UnmanagedCallersOnly(EntryPoint = "refresh")]
    public static void OnRefresh()
    {
        Refresh();
    }

    [UnmanagedCallersOnly(EntryPoint = "select")]
    public static void OnSelect()
    {
        int selected = SelectedRow();
        if (selected < 0)
        {
            return;
        }

        ref ProcessRow row = ref s_rows[selected];
        Tell(row.Name, row.IsApp ? " selected."u8 : " is part of the system."u8);
    }

    [UnmanagedCallersOnly(EntryPoint = "endTask")]
    public static void OnEndTask()
    {
        int selected = SelectedRow();
        if (selected < 0)
        {
            s_status.SetText("Select an app in the list first."u8);
            return;
        }

        ref ProcessRow row = ref s_rows[selected];
        LogRequest("end "u8, row.Name);
        switch (Processes.End(row.Id))
        {
            case ProcessRequestResult.Done:
                Tell(row.Name, " ended."u8);
                break;
            case ProcessRequestResult.PartOfSystem:
                Tell(row.Name, " runs as long as the phone."u8);
                return;
            default:
                Tell(row.Name, " is already gone."u8);
                break;
        }

        // The list without it, now and not at the next second.
        Refresh();
    }

    [UnmanagedCallersOnly(EntryPoint = "switchTo")]
    public static void OnSwitchTo()
    {
        int selected = SelectedRow();
        if (selected < 0)
        {
            s_status.SetText("Select an app in the list first."u8);
            return;
        }

        ref ProcessRow row = ref s_rows[selected];
        LogRequest("switch to "u8, row.Name);
        switch (Processes.SwitchTo(row.Id))
        {
            case ProcessRequestResult.Done:
                break;
            case ProcessRequestResult.PartOfSystem:
                Tell(row.Name, " has no screen."u8);
                break;
            default:
                Tell(row.Name, " is already gone."u8);
                Refresh();
                break;
        }
    }

    // --- the sample ---------------------------------------------------------------------

    private static void Refresh()
    {
        int selected = SelectedRow();
        int selectedId = selected >= 0 ? s_rows[selected].Id : 0;

        ReadProcesses();
        ShowList(selectedId);
        ShowFigures();
    }

    /// <summary>Reads the processes into the rows: the apps, then the others.</summary>
    private static void ReadProcesses()
    {
        // A refresh right after another (a button's) reads the list again and keeps the shares.
        uint clock = Processes.Clock;
        uint elapsed = clock - s_sampleClock;
        bool measure = s_sampleCount == 0 || elapsed >= ShortestSampleMilliseconds;
        if (!measure)
        {
            elapsed = 0;
        }

        int count = Processes.Count;

        s_rowCount = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            bool apps = pass == 0;
            for (int i = 0; i < count && s_rowCount < MaxProcesses; i++)
            {
                int id = Processes.IdAt(i);
                ProcessFlags flags = Processes.FlagsOf(id);
                if (id == 0 || ((flags & ProcessFlags.App) != 0) != apps)
                {
                    continue;
                }

                ref ProcessRow row = ref s_rows[s_rowCount++];
                row.Read(id, flags);
                row.Share = ShareOf(id, row.CpuTime, elapsed);
            }
        }

        if (s_rowCount != s_loggedCount)
        {
            // A process started or ended: worth a line in the log.
            TextBuilder line = new(stackalloc byte[LineCapacity]);
            line.Append((uint)s_rowCount);
            line.Append(" processes"u8);
            App.Log(line.Text);
            s_loggedCount = s_rowCount;
        }

        if (!measure)
        {
            return;
        }

        for (int i = 0; i < s_rowCount; i++)
        {
            ref ProcessSample sample = ref s_samples[i];
            sample.Id = s_rows[i].Id;
            sample.CpuTime = s_rows[i].CpuTime;
            sample.Share = s_rows[i].Share;
        }

        s_sampleCount = s_rowCount;
        s_sampleClock = clock;
    }

    /// <summary>
    /// A process's share of the CPU: how much its time grew since the last sample, over the time
    /// elapsed. With no time elapsed to measure over, the share it had at that sample. -1 for a
    /// process the last sample did not have.
    /// </summary>
    private static int ShareOf(int id, uint cpuTime, uint elapsed)
    {
        for (int i = 0; i < s_sampleCount; i++)
        {
            ref ProcessSample sample = ref s_samples[i];
            if (sample.Id != id)
            {
                continue;
            }

            if (elapsed == 0)
            {
                return sample.Share;
            }

            uint share = (cpuTime - sample.CpuTime) * 1000 / elapsed;
            return share > 1000 ? 1000 : (int)share;
        }

        return -1;
    }

    // --- the screen ---------------------------------------------------------------------

    /// <summary>The row selected in the list, or -1 for none.</summary>
    private static int SelectedRow()
    {
        int index = s_list.SelectedIndex;
        return index >= 0 && index < s_rowCount ? index : -1;
    }

    /// <summary>The list from the rows. The process that was selected stays selected.</summary>
    private static void ShowList(int selectedId)
    {
        TextBuilder items = new(s_itemsText);
        for (int i = 0; i < s_rowCount; i++)
        {
            ref ProcessRow row = ref s_rows[i];
            if (i > 0)
            {
                items.Append("\n"u8);
            }

            items.Append(row.Name);
            items.Append("\t"u8);
            items.Append(row.IsRunning ? "Running"u8 : "Suspended"u8);
            if (row.Share >= 0)
            {
                items.Append("  "u8);
                items.AppendPercent((uint)row.Share);
            }

            items.Append("  "u8);
            items.AppendClock(row.CpuTime / 1000);
        }

        s_list.SetItems(items.Text);

        for (int i = 0; i < s_rowCount; i++)
        {
            if (s_rows[i].Id == selectedId)
            {
                s_list.SelectedIndex = i;
            }
        }
    }

    /// <summary>The figures of the card.</summary>
    private static void ShowFigures()
    {
        TextBuilder line = new(stackalloc byte[LineCapacity]);

        // Every process runs on the one loop: their shares make the CPU's.
        int cpu = -1;
        for (int i = 0; i < s_rowCount; i++)
        {
            if (s_rows[i].Share >= 0)
            {
                cpu = (cpu < 0 ? 0 : cpu) + s_rows[i].Share;
            }
        }

        if (cpu >= 0)
        {
            line.AppendPercent(cpu > 1000 ? 1000 : (uint)cpu);
        }

        s_cpu.SetText(line.Text);

        // In kilobytes first: the bytes of a few gigabytes do not fit 32 bits.
        uint total = Memory.TotalPages;
        uint used = total - Memory.FreePages;
        uint pageKilobytes = Memory.PageSize / 1024;
        line.Clear();
        line.Append(used * pageKilobytes / 1024);
        line.Append(" MB of "u8);
        line.Append(total * pageKilobytes / 1024);
        line.Append(" MB"u8);
        s_memory.SetText(line.Text);

        line.Clear();
        line.AppendClock(Phone.Uptime / 1000);
        s_uptime.SetText(line.Text);

        line.Clear();
        line.Append((uint)Processes.ThreadCount);
        s_threads.SetText(line.Text);

        line.Clear();
        line.Append(Memory.Collections);
        s_collections.SetText(line.Text);
    }

    /// <summary>The status line: a process's name, then what became of it.</summary>
    private static void Tell(ReadOnlySpan<byte> name, ReadOnlySpan<byte> what)
    {
        TextBuilder line = new(stackalloc byte[LineCapacity]);
        line.Append(name);
        line.Append(what);
        s_status.SetText(line.Text);
    }

    /// <summary>A line in the system's log: what is asked, and of which process.</summary>
    private static void LogRequest(ReadOnlySpan<byte> what, ReadOnlySpan<byte> name)
    {
        TextBuilder line = new(stackalloc byte[LineCapacity]);
        line.Append(what);
        line.Append(name);
        App.Log(line.Text);
    }
}
