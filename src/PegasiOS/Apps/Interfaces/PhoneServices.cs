// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Hardware;
using PegasiOS.Processes;
using PegasiOS.Storage;

namespace PegasiOS.Apps.Interfaces;

/// <summary>
/// What of the phone the system's interfaces work on: its processes, what the kernel found of
/// the machine, its storage. The shell has one, and the interfaces of every app are made over
/// it. An app never holds it: an interface hands out what its own functions give, to an app
/// whose manifest names it.
/// </summary>
internal sealed class PhoneServices
{
    /// <summary>The phone's processes.</summary>
    public ProcessTable Processes { get; }

    /// <summary>What the kernel found of the machine.</summary>
    public PhoneFacts Facts { get; }

    /// <summary>The phone's storage.</summary>
    public IFileStore Storage { get; }

    public PhoneServices(ProcessTable processes, PhoneFacts facts, IFileStore storage)
    {
        Processes = processes;
        Facts = facts;
        Storage = storage;
    }
}
