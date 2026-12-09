// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System;

/// <summary>The root of every type.</summary>
public class Object
{
#pragma warning disable CS0169 // Never read here: the compiler's contract is that an object starts with its type.
    private nint _methodTable;
#pragma warning restore CS0169
}
