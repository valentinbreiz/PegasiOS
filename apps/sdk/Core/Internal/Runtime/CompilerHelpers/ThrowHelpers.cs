// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Runtime.CompilerServices;
using PegasiOS.Sdk;

namespace Internal.Runtime.CompilerHelpers;

/// <summary>
/// What compiled code calls where C# would throw: an index outside a span, a division by
/// zero, an overflow in checked arithmetic. An app has no exceptions. It stops: the reason
/// goes to the system's log, then the module traps, which the system shows on the app's
/// screen. The compiler looks the nine private methods up by name.
/// </summary>
internal static class ThrowHelpers
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ThrowIndexOutOfRangeException()
    {
        Stop("an index is outside its span"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ThrowArgumentOutOfRangeException()
    {
        Stop("a part asked of a span is outside it"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowOverflowException()
    {
        Stop("a number does not fit its type"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowNullReferenceException()
    {
        Stop("a null reference was used, or the stack is full"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowDivideByZeroException()
    {
        Stop("a division by zero"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowDataMisalignedException()
    {
        Stop("a value is read at an address it cannot be at"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ThrowArgumentException()
    {
        Stop("an argument is not valid"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowPlatformNotSupportedException()
    {
        Stop("the app uses what a phone app does not have"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowNotImplementedException()
    {
        Stop("the app uses what a phone app does not have"u8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Stop(ReadOnlySpan<byte> reason)
    {
        App.Log(reason);
        AppRuntime.Trap();
    }
}
