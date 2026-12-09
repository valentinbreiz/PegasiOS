// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System;

/// <summary>
/// Copies and fills. A span's CopyTo ends here, and so does the compiler for a struct too
/// large to copy or clear in a few instructions: it looks the three up by name. The loops
/// are runtime.c's: compiled C# checks every address it reads or writes through, C does not.
/// </summary>
internal static unsafe class SpanHelpers
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Memmove(ref byte destination, ref byte source, nuint count)
    {
        Move(Unsafe.AsPointer(ref destination), Unsafe.AsPointer(ref source), count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Fill(ref byte destination, byte value, nuint count)
    {
        Set(Unsafe.AsPointer(ref destination), value, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ClearWithoutReferences(ref byte destination, nuint count)
    {
        Set(Unsafe.AsPointer(ref destination), 0, count);
    }

    [SuppressGCTransition]
    [DllImport("*", EntryPoint = "memmove")]
    private static extern void* Move(void* destination, void* source, nuint count);

    [SuppressGCTransition]
    [DllImport("*", EntryPoint = "memset")]
    private static extern void* Set(void* destination, int value, nuint count);
}
