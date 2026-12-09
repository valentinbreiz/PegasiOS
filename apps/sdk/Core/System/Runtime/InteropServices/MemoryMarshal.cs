// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.InteropServices;

/// <summary>
/// Makes a span from a reference and a length. The C# compiler calls it from an app's own
/// assembly, for a struct marked <see cref="System.Runtime.CompilerServices.InlineArrayAttribute" />,
/// with the struct's own length. Called by hand, nothing checks the length: an app has no
/// reason to.
/// </summary>
public static class MemoryMarshal
{
    public static Span<T> CreateSpan<T>(scoped ref T reference, int length)
    {
        return new Span<T>(ref System.Runtime.CompilerServices.Unsafe.AsRef(in reference), length);
    }

    public static ReadOnlySpan<T> CreateReadOnlySpan<T>(scoped ref readonly T reference, int length)
    {
        return new ReadOnlySpan<T>(ref System.Runtime.CompilerServices.Unsafe.AsRef(in reference), length);
    }
}
