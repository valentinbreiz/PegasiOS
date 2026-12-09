// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.CompilerServices;

/// <summary>What <see cref="MethodImplAttribute" /> asks of the compiler.</summary>
[Flags]
public enum MethodImplOptions
{
    /// <summary>Keep the method a call: for what runs once in a while, like stopping the app.</summary>
    NoInlining = 0x0008,

    /// <summary>Put the method's body where it is called: for what runs for every value of a span.</summary>
    AggressiveInlining = 0x0100,
}
