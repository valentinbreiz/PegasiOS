// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;

namespace PegasiOS.Sdk;

/// <summary>What <see cref="Processes.FlagsOf" /> says of a process.</summary>
[Flags]
public enum ProcessFlags
{
    None = 0,

    /// <summary>An app, which has a screen and can be ended.</summary>
    App = 1,

    /// <summary>It runs now; an app without it waits where it was.</summary>
    Running = 2,
}
