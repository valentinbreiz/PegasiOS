// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.InteropServices;

/// <summary>
/// Makes a static method a function the module exports, under the name EntryPoint: what the
/// system calls. "start" runs once when the app is loaded; an event of the layout runs the one
/// it names (onClick="endTask"); a timer runs the one App.Every was given. Each takes nothing
/// and returns nothing. C# code cannot call such a method itself.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnmanagedCallersOnlyAttribute : Attribute
{
    public string? EntryPoint;
}
