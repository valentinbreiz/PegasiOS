// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System.Runtime.CompilerServices;

/// <summary>
/// Makes a struct with one field a run of that many values of the field's type, held in
/// place: in a static field, it is a table that needs no heap. It indexes like an array and
/// converts to a <see cref="Span{T}" />.
/// </summary>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class InlineArrayAttribute : Attribute
{
    public int Length { get; }

    public InlineArrayAttribute(int length)
    {
        Length = length;
    }
}
