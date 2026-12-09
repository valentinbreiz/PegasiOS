// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Apps.Wasm;

/// <summary>A function of an app's module the kernel calls on a period, while the app is on the screen.</summary>
internal sealed class AppTimer
{
    /// <summary>The name the module exports the function under.</summary>
    public string Handler { get; }

    /// <summary>The period, in milliseconds.</summary>
    public int Interval { get; }

    /// <summary>When the next call is due, on the clock the app is ticked with. Negative until the first tick sets it.</summary>
    public long Due { get; set; } = -1;

    public AppTimer(string handler, int interval)
    {
        Handler = handler;
        Interval = interval;
    }
}
