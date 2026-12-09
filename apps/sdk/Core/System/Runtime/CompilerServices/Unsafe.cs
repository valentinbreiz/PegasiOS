// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.CompilerServices;

/// <summary>
/// What a span is made with: a reference seen as another type, or moved by a number of
/// values. The compiler writes each body itself.
/// <para>
/// It is public because the C# compiler calls it from an app's own assembly, for a struct
/// marked <see cref="InlineArrayAttribute" />. Called by hand it skips every check a span
/// makes: an app has no reason to.
/// </para>
/// </summary>
public static unsafe class Unsafe
{
    [Intrinsic]
    public static void* AsPointer<T>(ref T value)
    {
        return AsPointer(ref value);
    }

    [Intrinsic]
    public static ref T AsRef<T>(void* source)
    {
        return ref AsRef<T>(source);
    }

    [Intrinsic]
    public static ref T AsRef<T>(scoped ref readonly T source)
    {
        return ref AsRef(in source);
    }

    [Intrinsic]
    public static ref TTo As<TFrom, TTo>(ref TFrom source)
    {
        return ref As<TFrom, TTo>(ref source);
    }

    [Intrinsic]
    public static ref T Add<T>(ref T source, int elementOffset)
    {
        return ref Add(ref source, elementOffset);
    }

    [Intrinsic]
    public static ref T NullRef<T>()
    {
        return ref NullRef<T>();
    }

    [Intrinsic]
    public static int SizeOf<T>()
    {
        return SizeOf<T>();
    }
}
