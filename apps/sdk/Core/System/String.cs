// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace System;

/// <summary>
/// The type of a "..." literal, in UTF-16: what an attribute takes a name as. An app has no
/// other use for one: a text goes to the system in UTF-8, which is what a "..."u8 literal is.
/// </summary>
public sealed class String
{
    /// <summary>The length of the string, in UTF-16 code units.</summary>
    public readonly int Length;
}
